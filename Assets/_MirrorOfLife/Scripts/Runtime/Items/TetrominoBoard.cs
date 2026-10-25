using UnityEngine;
using UnityEngine.Rendering;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/Items/Tetromino Board")]
    public sealed class TetrominoBoard : MonoBehaviour
    {
        [Min(4)] public int columns = 10, rows = 12;
        [Min(.1f)] public float cellSize = .7f;
        [Min(.02f)] public float fallInterval = .5f;
        [Min(.1f)] public float depth = .8f;
        [Tooltip("I, O, T, S, Z, J, L. Falling previews never have collision.")]
        public Material[] pieceMaterials = new Material[TetrominoShape.Count];
        public LayerMask obstacleMask = ~0;
        [Tooltip("The player is always included in block collision checks, even on Ignore Raycast or outside the terrain mask.")]
        public SideMotor protectedPlayer;
        public bool clearFullRows;

        private TetrominoGrid grid;
        private Transform lockedRoot, previewRoot;
        private readonly GameObject[] preview = new GameObject[4];
        private readonly Collider[] overlaps = new Collider[64];
        private readonly RaycastHit[] sweepHits = new RaycastHit[64];
        private Material fallbackMaterial;
        private MaterialPropertyBlock previewProperties;
        private bool previewVisible;
        private int displayedVersion = -1;
        private float fallElapsed;
        private TetrominoGrid Grid
        {
            get
            {
                if (grid == null) grid = new TetrominoGrid(columns, rows, CanOccupyWorld, CanTravelWorld);
                grid.ClearFullRows = clearFullRows;
                return grid;
            }
        }
        public bool IsFalling { get { return Grid.IsFalling; } }
        public bool HasActivePiece { get { return Grid.HasActivePiece; } }
        public bool IsBlocked { get { return Grid.IsBlocked; } }
        public int SelectedIndex { get { return Grid.SelectedIndex; } }
        public int Rotation { get { return Grid.Rotation; } }
        public int LockedCellCount { get { return Grid.LockedCellCount; } }
        public string SelectedName { get { return TetrominoShape.Name(SelectedIndex); } }
        public Vector2Int[] PreviewCells { get { return Grid.PreviewCells; } }
        public Vector3 ViewCenter { get { return transform.TransformPoint(new Vector3(Mathf.Max(4, columns) * cellSize * .5f, Mathf.Max(4, rows) * cellSize * .5f, 0)); } }
        public float ViewHeight { get { return Mathf.Max(4, rows) * cellSize * Mathf.Abs(transform.lossyScale.y); } }
        public float ViewWidth { get { return Mathf.Max(4, columns) * cellSize * Mathf.Abs(transform.lossyScale.x); } }
        public Vector3 CellToWorld(Vector2Int cell) { return transform.TransformPoint(CellPosition(cell)); }
        public int CellAt(int x, int y) { return Grid.CellAt(x, y); }
        private Vector3 CellPosition(Vector2Int cell) { return new Vector3((cell.x + .5f) * cellSize, (cell.y + .5f) * cellSize, 0); }

        private void Awake()
        {
            if (protectedPlayer == null)
                protectedPlayer = System.Array.Find(FindObjectsByType<SideMotor>(FindObjectsSortMode.None),
                    actor => actor.gameObject.scene == gameObject.scene);
            SyncVisuals();
        }
        private int CollisionMask { get { return obstacleMask.value | (protectedPlayer != null ? 1 << protectedPlayer.gameObject.layer : 0); } }
        public bool TryCyclePiece() { bool changed = Grid.TryCyclePiece(); if (changed) fallElapsed = 0; SyncVisuals(); return changed; }
        public bool TryMove(int direction) { bool changed = Grid.TryMove(direction); SyncVisuals(); return changed; }
        public bool TryRotate() { bool changed = Grid.TryRotate(); SyncVisuals(); return changed; }
        public bool TryDrop() { bool changed = Grid.TryDrop(); if (changed) fallElapsed = 0; SyncVisuals(); return changed; }
        // The console supplies simulation time. Hiding/exiting it does not reset the piece or timer.
        public void Tick(float dt)
        {
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            var model = Grid;
            model.RefreshActive();
            if (!model.IsFalling) { SyncVisuals(); return; }
            fallElapsed += dt;
            float interval = Mathf.Max(.02f, fallInterval);
            int steps = 0;
            while (fallElapsed >= interval && model.IsFalling && steps++ < model.Rows + 1)
            {
                fallElapsed -= interval;
                model.StepDown();
            }
            if (!model.IsFalling) fallElapsed = 0;
            SyncVisuals();
        }
        public void ResetBoard() { Grid.Reset(); fallElapsed = 0; SyncVisuals(); }
        public void SetPreviewVisible(bool visible) { previewVisible = visible; SyncVisuals(); }

        private Vector3 ProbeHalfSize
        {
            get
            {
                var scale = transform.lossyScale;
                return new Vector3(Mathf.Max(.001f, cellSize * Mathf.Abs(scale.x) * .5f - .003f),
                    Mathf.Max(.001f, cellSize * Mathf.Abs(scale.y) * .5f - .003f),
                    Mathf.Max(.001f, depth * Mathf.Abs(scale.z) * .5f - .003f));
            }
        }
        private bool External(Collider other) { return other != null && !other.transform.IsChildOf(transform); }
        private bool CanOccupyWorld(Vector2Int[] candidate)
        {
            foreach (var cell in candidate)
            {
                int count = Physics.OverlapBoxNonAlloc(CellToWorld(cell), ProbeHalfSize, overlaps, transform.rotation, CollisionMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++) if (External(overlaps[i])) return false;
                if (count == overlaps.Length) return false;
            }
            return true;
        }
        private bool CanTravelWorld(Vector2Int[] from, Vector2Int[] to)
        {
            for (int i = 0; i < from.Length; i++)
            {
                Vector3 start = CellToWorld(from[i]), delta = CellToWorld(to[i]) - start;
                if (delta.sqrMagnitude < .000001f) continue;
                int count = Physics.BoxCastNonAlloc(start, ProbeHalfSize, delta.normalized, sweepHits, transform.rotation,
                    delta.magnitude, CollisionMask, QueryTriggerInteraction.Ignore);
                for (int hit = 0; hit < count; hit++) if (External(sweepHits[hit].collider)) return false;
                if (count == sweepHits.Length) return false;
            }
            return true;
        }

        private Material PieceMaterial(int index)
        {
            if (pieceMaterials != null && index < pieceMaterials.Length && pieceMaterials[index] != null) return pieceMaterials[index];
            if (fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                fallbackMaterial = new Material(shader) { name = "Tetromino_Fallback_Runtime" };
                fallbackMaterial.color = new Color(.22f, .8f, .85f);
            }
            return fallbackMaterial;
        }
        private Transform CreateRoot(string objectName)
        {
            var root = new GameObject(objectName).transform;
            root.SetParent(transform, false); return root;
        }
        private GameObject Cube(string objectName, Transform parent, bool solid)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = objectName; cube.layer = 0; cube.transform.SetParent(parent, false);
            cube.transform.localScale = new Vector3(cellSize, cellSize, depth);
            var collider = cube.GetComponent<Collider>();
            collider.enabled = solid;
            if (!solid) Destroy(collider);
            var visual = cube.GetComponent<Renderer>();
            visual.shadowCastingMode = ShadowCastingMode.Off; visual.receiveShadows = false;
            return cube;
        }
        private void SyncVisuals()
        {
            var model = Grid;
            if (lockedRoot == null) lockedRoot = CreateRoot("LockedTetrominoCells");
            if (previewRoot == null)
            {
                previewRoot = CreateRoot("TetrominoPreview");
                for (int i = 0; i < preview.Length; i++) preview[i] = Cube("Preview_" + i, previewRoot, false);
                previewProperties = new MaterialPropertyBlock();
            }
            if (displayedVersion != model.Version)
            {
                foreach (Transform child in lockedRoot)
                {
                    foreach (var collider in child.GetComponentsInChildren<Collider>()) collider.enabled = false;
                    child.gameObject.SetActive(false); Destroy(child.gameObject);
                }
                for (int y = 0; y < model.Rows; y++) for (int x = 0; x < model.Columns; x++)
                {
                    int piece = model.CellAt(x, y);
                    if (piece < 0) continue;
                    var cube = Cube("Cell_" + x + "_" + y, lockedRoot, true);
                    cube.transform.localPosition = CellPosition(new Vector2Int(x, y));
                    cube.GetComponent<Renderer>().sharedMaterial = PieceMaterial(piece);
                }
                displayedVersion = model.Version; Physics.SyncTransforms();
            }
            previewRoot.gameObject.SetActive(previewVisible);
            var active = model.PreviewCells;
            Material material = PieceMaterial(model.SelectedIndex);
            Color tint = model.IsBlocked ? new Color(1, .2f, .2f) : model.IsFalling ? material.color : Color.Lerp(material.color, Color.white, .4f);
            previewProperties.SetColor("_BaseColor", tint); previewProperties.SetColor("_Color", tint);
            for (int i = 0; i < preview.Length; i++)
            {
                preview[i].transform.localPosition = CellPosition(active[i]);
                var renderer = preview[i].GetComponent<Renderer>();
                renderer.sharedMaterial = material; renderer.SetPropertyBlock(previewProperties);
            }
        }
        private void OnDestroy() { if (fallbackMaterial != null) Destroy(fallbackMaterial); }
    }
}
