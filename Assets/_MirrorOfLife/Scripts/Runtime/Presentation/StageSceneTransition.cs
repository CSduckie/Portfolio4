using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>A persistent iris covers loading and reveals the initialized destination actor.</summary>
    [DefaultExecutionOrder(10000)]
    [AddComponentMenu("Mirror Of Life/Presentation/Stage Scene Transition")]
    public sealed class StageSceneTransition : MonoBehaviour
    {
        public enum Phase { Closing, Black, Opening, Finished }
        public StageIrisGraphic iris;
        public static StageSceneTransition Active { get; private set; }
        public Phase CurrentPhase { get; private set; }
        public float Aperture { get; private set; } = 1f;
        public Vector2 FocusViewport { get; private set; } = new Vector2(.5f, .5f);
        private GameSession source, arrival, focus;
        private SessionState original;
        private string destination;
        private AsyncOperation loading;
        private float closeSeconds, blackSeconds, openSeconds;
        private bool finished;
        public bool LoadStarted { get { return loading != null; } }

        internal static void Begin(GameSession owner, string sceneName)
        {
            if (Active != null) throw new InvalidOperationException("A stage transition is already active.");
            var prefab = owner.tuning != null ? owner.tuning.stageTransitionPrefab : null;
            var value = prefab != null ? Instantiate(prefab) :
                new GameObject("StageSceneTransition", typeof(RectTransform)).AddComponent<StageSceneTransition>();
            Active = value;
            value.source = owner; value.focus = owner; value.original = owner.State;
            value.destination = sceneName;
            value.closeSeconds = SafeDuration(owner.tuning != null ? owner.tuning.stageCloseSeconds : .55f, .55f);
            value.blackSeconds = SafeDuration(owner.tuning != null ? owner.tuning.stageBlackSeconds : .12f, .12f);
            value.openSeconds = SafeDuration(owner.tuning != null ? owner.tuning.stageOpenSeconds : .7f, .7f);
            value.EnsureOverlay();
            DontDestroyOnLoad(value.gameObject);
            value.CurrentPhase = Phase.Closing;
            value.UpdateFocus(); value.SetAperture(1f);
            owner.BeginSceneChange();
            value.StartCoroutine(value.Cross());
        }

        private static float SafeDuration(float value, float fallback)
        { return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, .01f, 10f); }

        public void EnsureOverlay()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true; canvas.sortingOrder = 32767;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1f;
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            if (iris == null) iris = GetComponentInChildren<StageIrisGraphic>(true);
            if (iris == null)
            {
                var child = new GameObject("Iris", typeof(RectTransform), typeof(CanvasRenderer), typeof(StageIrisGraphic));
                child.transform.SetParent(transform, false);
                iris = child.GetComponent<StageIrisGraphic>();
            }
            var rect = iris.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            iris.color = Color.black; iris.raycastTarget = true;
            iris.gameObject.SetActive(true);
        }

        private IEnumerator Cross()
        {
            yield return Animate(1f, 0f, closeSeconds);
            CurrentPhase = Phase.Black;
            // Render at least one completely black frame before activating any new scene.
            SetAperture(0f);
            yield return null;
            for (float elapsed = 0; elapsed < blackSeconds; elapsed += Time.unscaledDeltaTime) yield return null;
            try { loading = StageTransfer.LoadCovered(source); }
            catch (Exception error) { Debug.LogWarning("Stage load failed: " + error.Message); }
            if (loading == null)
            {
                StageTransfer.DiscardPending();
                if (source != null) source.RestoreSceneChangeState(original);
                focus = source;
                CurrentPhase = Phase.Opening;
                yield return Animate(0f, 1f, openSeconds);
                if (source != null) source.Tell("The next scene could not load. Your progress is unchanged.");
                Finish();
                yield break;
            }
            while (!loading.isDone) yield return null;
            // Awake consumes the handoff; Start positions the actor, applies its age and selects the view.
            float deadline = Time.realtimeSinceStartup + 5f;
            while (arrival == null && Time.realtimeSinceStartup < deadline)
            {
                foreach (var candidate in FindObjectsByType<GameSession>(FindObjectsSortMode.None))
                    if (candidate.ReceivedStageTransfer && StageTransfer.Matches(candidate.gameObject.scene, destination))
                    { arrival = candidate; break; }
                if (arrival == null) yield return null;
            }
            while (arrival != null && !arrival.HasStarted && Time.realtimeSinceStartup < deadline) yield return null;
            focus = arrival;
            // Other Start methods may also adjust the authored spawn. Cover their first LateUpdate.
            yield return null;
            if (arrival != null)
            {
                arrival.BeginSceneChange();
                if (arrival.presentation != null)
                {
                    var rig = arrival.presentation.cameraRig;
                    if (rig != null) rig.RequestSideSnap();
                    arrival.presentation.SyncMirrorView();
                }
                arrival.RestoreWorldView();
            }
            yield return null;
            UpdateFocus();
            CurrentPhase = Phase.Opening;
            yield return Animate(0f, 1f, openSeconds);
            if (arrival == null) Debug.LogWarning("The loaded scene has no initialized GameSession; revealing the scene without a player focus.");
            Finish();
        }

        private IEnumerator Animate(float from, float to, float seconds)
        {
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                SetAperture(Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, elapsed / seconds)));
                yield return null;
            }
            SetAperture(to);
        }
        private void SetAperture(float value)
        {
            Aperture = Mathf.Clamp01(value);
            if (iris != null) iris.SetAperture(FocusViewport, Aperture);
        }
        private void LateUpdate()
        {
            if (finished) return;
            UpdateFocus();
            if (iris != null) iris.SetAperture(FocusViewport, Aperture);
        }
        public static Vector3 PlayerFocus(GameSession session)
        {
            var side = session.side;
            var visual = side.GetComponent<SideCharacterVisual>();
            if (visual != null && visual.animator != null)
            {
                bool found = false; Bounds bounds = default;
                foreach (var renderer in visual.animator.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    if (!found) { bounds = renderer.bounds; found = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                if (found) return bounds.center;
            }
            if (side.body != null && side.body.enabled && side.body.gameObject.activeInHierarchy) return side.body.bounds.center;
            var controller = side.GetComponent<CharacterController>();
            return controller != null ? controller.transform.TransformPoint(controller.center) : side.transform.position + Vector3.up * .65f;
        }
        private void UpdateFocus()
        {
            if (focus == null || focus.State == null || focus.side == null) return;
            // Normal stage exits are in 2D. A future room-triggered load falls back to screen centre.
            var camera = focus.State.Mode == WorldMode.Side ? focus.sideCamera : focus.roomCamera;
            if (camera == null || focus.State.Mode != WorldMode.Side)
            { FocusViewport = new Vector2(.5f, .5f); return; }
            var screen = camera.WorldToScreenPoint(PlayerFocus(focus));
            if (screen.z <= 0 || Screen.width <= 0 || Screen.height <= 0)
            { FocusViewport = new Vector2(.5f, .5f); return; }
            FocusViewport = new Vector2(Mathf.Clamp01(screen.x / Screen.width), Mathf.Clamp01(screen.y / Screen.height));
        }
        internal static bool CancelActive()
        {
            var value = Active;
            if (value == null) return true;
            // Unity cannot cancel an activated scene load. Finish that handoff with the black cover intact.
            if (value.loading != null && (!value.loading.isDone || value.arrival == null || !value.arrival.HasStarted)) return false;
            value.StopAllCoroutines();
            if (value.source != null && value.loading == null) value.source.RestoreSceneChangeState(value.original);
            value.Finish();
            return true;
        }
        private void Finish()
        {
            if (finished) return;
            finished = true; CurrentPhase = Phase.Finished; SetAperture(1f);
            if (source != null) source.EndSceneChange();
            if (arrival != null) arrival.EndSceneChange();
            if (Active == this) Active = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
        private void OnDestroy()
        {
            if (Active != this) return;
            Active = null;
            if (source != null) source.EndSceneChange();
            if (arrival != null) arrival.EndSceneChange();
            StageTransfer.DiscardPending();
        }
    }
}
