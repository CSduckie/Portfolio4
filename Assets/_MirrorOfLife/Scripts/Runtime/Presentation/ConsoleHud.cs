using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Screen-space piece preview and the controls for the construction console.</summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class ConsoleHud : MonoBehaviour
    {
        public GameSession session;
        [Min(12)] public float previewCellSize = 20f;
        public Color cellColor = new Color(.38f, .89f, .84f, 1);
        private CanvasGroup visibility;
        private Text caption, instruction, feedback;
        private Image[] cells;

        private void Awake() { Build(); }

        public void Build()
        {
            // Play-mode/script reloads can retain an empty array while native UI references expire.
            if (visibility == null) visibility = GetComponent<CanvasGroup>();
            if (visibility == null) visibility = gameObject.AddComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            if (HasBuiltElements()) return;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-24, 24);
            rect.sizeDelta = new Vector2(130, 124);
            var backing = gameObject.GetComponent<Image>();
            if (backing == null) backing = gameObject.AddComponent<Image>();
            backing.enabled = false;
            backing.raycastTarget = false;
            caption = MakeText("SelectedPiece", new Vector2(0, 105), new Vector2(130, 27), 17);
            feedback = MakeText("State", new Vector2(0, 66), new Vector2(630, 25), 17);
            instruction = MakeText("Controls", new Vector2(0, 28), new Vector2(640, 40), 17);
            feedback.gameObject.SetActive(false);
            instruction.gameObject.SetActive(false);
            cells = new Image[4];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = FindOrCreateGraphic<Image>("PreviewCell_" + i);
                cells[i].raycastTarget = false;
                cells[i].color = cellColor;
                cells[i].rectTransform.anchorMin = cells[i].rectTransform.anchorMax = new Vector2(.5f, 0);
            }
            visibility.alpha = session != null && session.studentConsole != null && session.studentConsole.IsActive ? 1 : 0;
        }

        private bool HasBuiltElements()
        {
            if (caption == null || instruction == null || feedback == null || cells == null || cells.Length != 4)
                return false;
            foreach (var cell in cells) if (cell == null) return false;
            return true;
        }

        private T FindOrCreateGraphic<T>(string name) where T : Graphic
        {
            var child = transform.Find(name);
            if (child == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                child = go.transform;
            }
            var graphic = child.GetComponent<T>();
            return graphic != null ? graphic : child.gameObject.AddComponent<T>();
        }

        private Text MakeText(string name, Vector2 position, Vector2 size, int fontSize)
        {
            var text = FindOrCreateGraphic<Text>(name);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = new Color(.87f, .95f, .95f);
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(.5f, 0);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            return text;
        }

        private void LateUpdate()
        {
            Build();
            var controller = session != null ? session.studentConsole : null;
            bool active = controller != null && controller.IsActive && !session.IsTransitioning && !session.IsChangingScene && !session.MenuOpen;
            visibility.alpha = active ? 1 : 0;
            if (!active) return;
            var board = controller.Board;
            caption.text = "当前积木";
            var font = ChildhoodRoomChinese.ResolveFont(session);
            if (font != null) caption.font = font;
            instruction.text = controller.leftKey.ToString().ToUpperInvariant() + " / " + controller.rightKey.ToString().ToUpperInvariant()
                + "  Move   " + controller.rotateKey.ToString().ToUpperInvariant()
                + "  Rotate   " + controller.cycleKey.ToString().ToUpperInvariant() + "  Next piece\n"
                + controller.dropKey.ToString().ToUpperInvariant() + "  Drop   "
                + controller.useKey.ToString().ToUpperInvariant() + "  Exit   ESC  Pause";
            feedback.text = session.MenuOpen ? "Paused"
                : controller.IsBlending ? "Adjusting the view..."
                : board != null && board.IsBlocked ? "Board blocked / R to reset"
                : board != null && board.IsFalling ? "Move and rotate while the piece falls."
                : "Select a piece, position it, then drop.";
            Vector2Int[] shape = board != null ? board.PreviewCells : null;
            if (shape == null || shape.Length == 0)
            {
                foreach (var cell in cells) cell.gameObject.SetActive(false);
                return;
            }
            Vector2 min = shape[0], max = shape[0];
            foreach (Vector2Int point in shape)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            Vector2 center = (min + max) * .5f;
            float size = Mathf.Clamp(previewCellSize, 12, 20);
            Color selectedColor = cellColor;
            if (board.pieceMaterials != null && board.SelectedIndex >= 0 && board.SelectedIndex < board.pieceMaterials.Length)
            {
                var material = board.pieceMaterials[board.SelectedIndex];
                if (material != null && material.HasProperty("_BaseColor")) selectedColor = material.GetColor("_BaseColor");
            }
            for (int i = 0; i < cells.Length; i++)
            {
                bool shown = i < shape.Length;
                cells[i].gameObject.SetActive(shown);
                if (!shown) continue;
                cells[i].color = selectedColor;
                cells[i].rectTransform.sizeDelta = Vector2.one * (size - 2);
                cells[i].rectTransform.anchoredPosition = new Vector2(0, 55) + ((Vector2)shape[i] - center) * size;
            }
        }
    }
}
