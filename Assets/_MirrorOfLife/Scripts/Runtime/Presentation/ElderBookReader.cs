using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MirrorOfLife
{
    // A session-owned reading modal. Scene screenshots remain assets owned by the clue.
    [DefaultExecutionOrder(-90)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Elder/Book Reader")]
    public sealed class ElderBookReader : MonoBehaviour
    {
        public const float OpeningSeconds = .28f;
        public GameSession Session { get; private set; }
        public ElderBookClue Source { get; private set; }
        public bool IsOpen { get; private set; }
        public int PageIndex { get; private set; }
        public int PageCount { get { return readingPages != null ? readingPages.Length : 0; } }
        public ElderBookPage CurrentPage { get { return PageCount > 0 ? readingPages[PageIndex] : null; } }
        public bool IsReady { get { return IsOpen && openingElapsed >= OpeningSeconds; } }
        public bool BlocksInput { get { return IsOpen || Time.frameCount == closedFrame; } }
        public bool CanFinish { get { return ValidReadingContext && ReadyForPageInput && PageIndex == PageCount - 1 && furthestPage == PageCount - 1; } }
        public RawImage PageImage { get { return picture; } }
        public Canvas ReadingCanvas { get { return canvas; } }

        private ElderBookPage[] readingPages;
        private SessionState readingState;
        private RoomInteractor pausedUser;
        private bool userWasEnabled, restorePending;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;
        private int closedFrame = -1, pageShownFrame, furthestPage;
        private float openingElapsed;
        private Canvas canvas;
        private CanvasGroup contentGroup;
        private RectTransform spread;
        private RawImage picture;
        private Text title, caption, pageLabel, indexLabel;
        private Button previous, next, close;
        private Font font;
        private static readonly Color Ink = new Color(.16f, .19f, .17f);
        private static readonly Color MutedInk = new Color(.37f, .40f, .35f);
        private static readonly Color Accent = new Color(.38f, .26f, .15f);
        private bool ReadyForPageInput { get { return IsReady && Time.frameCount > pageShownFrame; } }
        private bool ValidReadingContext { get { return Source != null && Source.isActiveAndEnabled && Source.IsConfigured &&
            Session != null && Session.State == readingState && readingState != null && readingState.Age == LifeAge.Elder &&
            readingState.Mode == WorldMode.Room && !Session.IsChangingScene && !Session.IsTransitioning && !Session.MenuOpen; } }

        internal bool TryOpen(ElderBookClue clue)
        {
            if (!isActiveAndEnabled || IsOpen || clue == null || !clue.isActiveAndEnabled || !clue.IsConfigured ||
                clue.session == null || clue.session.gameObject != gameObject || !clue.session.RoomInputActive ||
                clue.session.State.Age != LifeAge.Elder || clue.gameObject.scene != gameObject.scene) return false;
            RestoreInteractor();
            Session = clue.session;
            if (Session.elderBookReader != null && Session.elderBookReader != this) return false;
            Session.elderBookReader = this;
            Source = clue;
            readingState = Session.State;
            // Freeze the authored sequence for this reading, without copying or owning the textures.
            readingPages = (ElderBookPage[])clue.pages.Clone();
            previousCursorLock = Cursor.lockState; previousCursorVisible = Cursor.visible;
            pausedUser = Session.checkpoints != null ? Session.checkpoints.interactor : null;
            userWasEnabled = pausedUser != null && pausedUser.enabled;
            if (pausedUser != null) pausedUser.enabled = false;
            PageIndex = furthestPage = 0; openingElapsed = 0; pageShownFrame = Time.frameCount;
            IsOpen = true;
            font = clue.readerFont != null ? clue.readerFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build(); RefreshPage(); UpdateOpening();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            return true;
        }

        public bool NextPage()
        {
            if (!ReadyForPageInput || PageIndex >= PageCount - 1) return false;
            PageIndex++; furthestPage = Mathf.Max(furthestPage, PageIndex);
            pageShownFrame = Time.frameCount; RefreshPage(); return true;
        }

        public bool PreviousPage()
        {
            if (!ReadyForPageInput || PageIndex == 0) return false;
            PageIndex--; pageShownFrame = Time.frameCount; RefreshPage(); return true;
        }

        public bool FinishReading()
        {
            if (!CanFinish || Source == null || !Source.CompleteReading(this)) return false;
            Close(); return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; closedFrame = Time.frameCount;
            if (canvas != null) canvas.gameObject.SetActive(false);
            Source = null; readingPages = null; readingState = null;
            restorePending = true;
            // Keep the interactor disabled through the closing input frame. E must not reopen the book.
            bool liveSession = Session != null && gameObject.activeInHierarchy;
            Cursor.lockState = liveSession ? previousCursorLock : CursorLockMode.None;
            Cursor.visible = liveSession ? previousCursorVisible : true;
        }

        private void RestoreInteractor()
        {
            if (pausedUser != null) pausedUser.enabled = userWasEnabled;
            pausedUser = null; restorePending = false;
        }

        private void Update()
        {
            if (restorePending && Time.frameCount > closedFrame)
            {
                RestoreInteractor();
                if (Session != null && Session.State != null) Session.UpdateCursor();
            }
            if (!IsOpen) return;
            if (!ValidReadingContext)
            { Close(); return; }
            openingElapsed = Mathf.Min(OpeningSeconds, openingElapsed + Time.unscaledDeltaTime);
            UpdateOpening(); RefreshButtons();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            var keys = Keyboard.current;
            if (keys != null && (keys.escapeKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame))
            { Close(); return; }
            if (!ReadyForPageInput) return;
            if (keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.pageUpKey.wasPressedThisFrame)
                { PreviousPage(); return; }
                if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame || keys.pageDownKey.wasPressedThisFrame)
                { NextPage(); return; }
                if (keys.eKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)
                { if (CanFinish) FinishReading(); else NextPage(); return; }
            }
            // Read the project's Input System directly; no extra EventSystem or legacy input is needed.
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            Vector2 position = mouse.position.ReadValue();
            if (Hit(close, position)) Close();
            else if (Hit(previous, position)) PreviousPage();
            else if (Hit(next, position)) { if (CanFinish) FinishReading(); else NextPage(); }
        }

        private static bool Hit(Button button, Vector2 position)
        {
            return button != null && button.interactable &&
                RectTransformUtility.RectangleContainsScreenPoint(button.transform as RectTransform, position, null);
        }

        private void UpdateOpening()
        {
            if (spread == null) return;
            float t = Mathf.SmoothStep(0, 1, openingElapsed / OpeningSeconds);
            var canvasRect = canvas.transform as RectTransform;
            float fit = Mathf.Min(1, Mathf.Min(canvasRect.rect.width / 1700, canvasRect.rect.height / 1040));
            // Lift the cover from below, then unfold the two pages around the spine.
            spread.localScale = new Vector3(Mathf.Lerp(.18f, 1, t) * fit, Mathf.Lerp(.68f, 1, t) * fit, 1);
            spread.anchoredPosition = new Vector2(0, Mathf.Lerp(-190, 0, t));
            spread.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-7, 0, t));
            contentGroup.alpha = Mathf.Clamp01((t - .18f) / .82f);
            if (close != null) ((RectTransform)close.transform).anchoredPosition = new Vector2(0, -484 * fit);
        }

        private void RefreshPage()
        {
            if (CurrentPage == null) return;
            picture.texture = CurrentPage.screenshot;
            picture.GetComponent<AspectRatioFitter>().aspectRatio =
                (float)CurrentPage.screenshot.width / Mathf.Max(1, CurrentPage.screenshot.height);
            title.text = string.IsNullOrWhiteSpace(CurrentPage.title) ? "A hidden passage" : CurrentPage.title;
            caption.text = string.IsNullOrWhiteSpace(CurrentPage.caption) ? Source.clueText : CurrentPage.caption;
            indexLabel.text = "PASSAGE " + (PageIndex + 1).ToString("00") + "  /  " + PageCount.ToString("00");
            pageLabel.text = (PageIndex + 1).ToString("00") + "    /    " + PageCount.ToString("00");
            next.GetComponentInChildren<Text>().text = PageIndex == PageCount - 1 ? "Finish reading  [E]" : "Next page  [ > ]";
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            if (previous == null) return;
            previous.interactable = ReadyForPageInput && PageIndex > 0;
            next.interactable = ReadyForPageInput;
            previous.image.color = previous.interactable ? new Color(.87f, .83f, .73f) : new Color(.91f, .88f, .80f);
            next.image.color = next.interactable ? Accent : new Color(.64f, .58f, .48f);
        }

        private RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            var rect = item.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }

        private Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false; return image;
        }

        private Text Label(string name, Transform parent, Vector2 position, Vector2 size, string value,
            int fontSize, Color color, FontStyle style = FontStyle.Normal, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var text = Rect(name, parent, position, size).gameObject.AddComponent<Text>();
            text.font = font; text.fontSize = fontSize; text.fontStyle = style; text.color = color;
            text.text = value; text.alignment = alignment; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private Button MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string value, Color background, Color foreground)
        {
            var image = Panel(name, parent, position, size, background);
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Label("Label", button.transform, Vector2.zero, size - new Vector2(18, 8), value, 24, foreground,
                FontStyle.Normal, TextAnchor.MiddleCenter);
            return button;
        }

        private void Build()
        {
            if (canvas != null) { Destroy(canvas.gameObject); canvas = null; }
            var root = new GameObject("ElderBookReadingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            var shade = Panel("ReadingBackdrop", root.transform, Vector2.zero, Vector2.zero, new Color(.035f, .045f, .04f, .94f));
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;
            spread = Rect("OpenBook", root.transform, Vector2.zero, new Vector2(1520, 850));
            contentGroup = spread.gameObject.AddComponent<CanvasGroup>();
            Panel("BookShadow", spread, new Vector2(10, -14), new Vector2(1540, 866), new Color(0, 0, 0, .42f));
            Panel("LinenCover", spread, Vector2.zero, new Vector2(1532, 862), new Color(.23f, .29f, .25f));
            Panel("PageEdges", spread, new Vector2(0, -5), new Vector2(1510, 842), new Color(.68f, .64f, .53f));
            Panel("LeftPage", spread, new Vector2(-375, 0), new Vector2(750, 824), new Color(.94f, .91f, .81f));
            Panel("RightPage", spread, new Vector2(375, 0), new Vector2(750, 824), new Color(.98f, .96f, .89f));
            Panel("SpineShadow", spread, Vector2.zero, new Vector2(10, 824), new Color(.30f, .26f, .19f, .25f));
            Panel("SpineHighlight", spread, new Vector2(7, 0), new Vector2(3, 824), new Color(1, 1, .94f, .6f));
            Label("BookEyebrow", spread, new Vector2(-370, 345), new Vector2(610, 34), "NOTES FROM THE ELDER YEARS", 20, MutedInk);
            Panel("LeftRule", spread, new Vector2(-370, 292), new Vector2(610, 1), new Color(.64f, .60f, .49f));
            indexLabel = Label("PassageIndex", spread, new Vector2(-370, 246), new Vector2(610, 34), "", 21, Accent);
            title = Label("PassageTitle", spread, new Vector2(-370, 160), new Vector2(610, 118), "", 42, Ink, FontStyle.Bold);
            caption = Label("PassageAnnotation", spread, new Vector2(-370, -54), new Vector2(610, 250), "", 29, Ink);
            Label("ReadingNote", spread, new Vector2(-370, -235), new Vector2(610, 78),
                "Turn through every marked passage.\nFinish on the last page to remember the route.", 22, MutedInk);
            Label("ImageEyebrow", spread, new Vector2(375, 345), new Vector2(610, 34), "A PLACE TO REMEMBER", 20, MutedInk);
            var frame = Panel("PhotographMat", spread, new Vector2(375, 55), new Vector2(650, 490), new Color(.81f, .78f, .68f));
            var imageArea = Rect("PhotographArea", frame.transform, Vector2.zero, new Vector2(626, 466));
            picture = Rect("SceneScreenshot", imageArea, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
            picture.color = Color.white; picture.raycastTarget = false;
            picture.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            Label("ImageCaption", spread, new Vector2(375, -234), new Vector2(610, 70),
                "Look for this passage in the mirror world.", 22, MutedInk, FontStyle.Italic, TextAnchor.MiddleCenter);
            previous = MakeButton("PreviousPage", spread, new Vector2(-531, -348), new Vector2(286, 56),
                "[ < ]  Previous", new Color(.87f, .83f, .73f), Ink);
            next = MakeButton("NextPage", spread, new Vector2(525, -348), new Vector2(330, 56), "", Accent, Color.white);
            pageLabel = Label("PageNumber", spread, new Vector2(130, -348), new Vector2(230, 50), "", 23, MutedInk,
                FontStyle.Normal, TextAnchor.MiddleCenter);
            close = MakeButton("CloseBook", root.transform, new Vector2(0, -484), new Vector2(450, 48),
                "Close book  [Esc]", new Color(.14f, .18f, .16f), new Color(.86f, .88f, .80f));
            previous.onClick.AddListener(() => PreviousPage());
            next.onClick.AddListener(() => { if (CanFinish) FinishReading(); else NextPage(); });
            close.onClick.AddListener(Close);
        }

        private void OnDisable() { Close(); RestoreInteractor(); }
        private void OnDestroy()
        {
            Close(); RestoreInteractor();
            if (Session != null && Session.elderBookReader == this) Session.elderBookReader = null;
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}
