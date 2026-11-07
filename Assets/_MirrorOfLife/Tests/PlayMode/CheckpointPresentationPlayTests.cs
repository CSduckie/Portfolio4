using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MirrorOfLife.Tests
{
    public sealed class CheckpointPresentationPlayTests
    {
        private GameSession session;
        private CheckpointToastHud toast;
        private GameObject fixture;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private IEnumerator Load(string scene)
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null; yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.room.enabled = session.side.enabled = false;
            if (session.checkpoints.interactor != null) session.checkpoints.interactor.enabled = false;
            if (session.sideInteractor != null) session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(1200, .06f, 70));
            toast = Object.FindObjectsByType<CheckpointToastHud>(FindObjectsSortMode.None)
                .Single(value => value.gameObject.scene == session.gameObject.scene);
            Assert.AreSame(session, toast.session);
            yield return null; yield return null;
        }

        private CheckpointPoint Point(string name, float x)
        {
            var go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(fixture.transform);
            go.transform.position = new Vector3(x, 0, 70);
            var trigger = go.GetComponent<BoxCollider>();
            trigger.center = new Vector3(0, .9f, 0); trigger.size = new Vector3(1.8f, 2, 1.4f);
            var point = go.AddComponent<CheckpointPoint>();
            point.session = session; point.requireGrounded = false;
            return point;
        }

        [UnityTest]
        public IEnumerator ActualArrivalFadesAndSameCheckpointDoesNotReplay()
        {
            yield return Load("Level1TestScene");
            Assert.IsFalse(toast.IsShowing, "Opening a level must not announce setup checkpoints.");
            Assert.AreEqual(0, toast.Alpha);
            string originalMessage = session.Message;
            session.checkpoints.SetCheckpoint(new Vector3(1200, .06f, 70), "toast_test");
            yield return null;
            Assert.IsFalse(toast.IsShowing, "Silent programmatic setup must remain silent.");
            fixture = new GameObject("CheckpointPresentationFixture");
            var first = Point("First", 1204);
            int notifications = 0;
            System.Action count = () => notifications++;
            session.checkpoints.CheckpointReached += count;
            try
            {
                session.side.Teleport(new Vector3(1204, .06f, 70));
                bool sawPartialIn = false, sawFull = false, sawPartialOut = false;
                float deadline = Time.realtimeSinceStartup + 6;
                do
                {
                    yield return null;
                    if (toast.Alpha > .001f && toast.Alpha < .999f)
                    {
                        if (sawFull) sawPartialOut = true;
                        else sawPartialIn = true;
                    }
                    if (toast.Alpha >= .999f) sawFull = true;
                } while ((notifications == 0 || toast.IsShowing) && Time.realtimeSinceStartup < deadline);
                Assert.AreEqual(1, notifications);
                Assert.IsTrue(first.IsActivated);
                Assert.AreEqual(first.RespawnPosition, session.checkpoints.CurrentPosition);
                Assert.IsTrue(sawPartialIn, "Arrival should fade in instead of appearing instantly.");
                Assert.IsTrue(sawFull, "Arrival should hold long enough to read.");
                Assert.IsTrue(sawPartialOut, "Arrival should fade out instead of disappearing instantly.");
                Assert.IsFalse(toast.IsShowing); Assert.AreEqual(0, toast.Alpha);
                Assert.AreEqual("到达检查点", toast.DisplayedText);
                Assert.AreEqual(originalMessage, session.Message, "Checkpoint arrival must not duplicate feedback in the bottom-left HUD.");
                Assert.AreEqual(new Vector2(0, 1), ((RectTransform)toast.transform).anchorMin);
                Assert.IsFalse(toast.GetComponent<CanvasGroup>().blocksRaycasts);
                Assert.IsEmpty(toast.GetComponentsInChildren<Image>(true), "Toast must have no rectangular backdrop.");

                session.side.Teleport(new Vector3(1200, .06f, 70));
                yield return null; yield return null;
                session.side.Teleport(new Vector3(1204, .06f, 70));
                yield return null; yield return null;
                Assert.AreEqual(1, notifications, "Reentering the current checkpoint must not replay the notification.");
                Assert.IsFalse(toast.IsShowing);
                Point("Second", 1208);
                session.side.Teleport(new Vector3(1208, .06f, 70));
                yield return null; yield return null;
                Assert.AreEqual(2, notifications);
                session.side.Teleport(new Vector3(1204, .06f, 70));
                yield return null; yield return null;
                Assert.AreEqual(3, notifications, "A -> B -> A should identify the newly selected checkpoint.");
                session.checkpoints.BeginStage();
                Assert.IsFalse(toast.IsShowing, "A new stage must clear a previous toast.");
            }
            finally { session.checkpoints.CheckpointReached -= count; }
        }

        [UnityTest]
        public IEnumerator AllFormalScenesHideCheckpointVisualsButKeepTriggers()
        {
            foreach (string sceneName in new[] { "Level1TestScene", "Level02", "Level03", "Level04" })
            {
                yield return Load(sceneName);
                var points = Object.FindObjectsByType<CheckpointPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(value => value.gameObject.scene == session.gameObject.scene).ToArray();
                Assert.IsNotEmpty(points, sceneName);
                foreach (var point in points)
                {
                    var volume = point.GetComponent<BoxCollider>();
                    Assert.IsNotNull(volume);
                    Assert.IsTrue(volume.enabled && volume.isTrigger, "Checkpoint trigger was disabled: " + point.name);
                    foreach (var renderer in point.GetComponentsInChildren<Renderer>(true)) Assert.IsFalse(renderer.enabled, point.name);
                    foreach (var renderer in point.indicators) if (renderer != null) Assert.IsFalse(renderer.enabled, point.name + " external indicator");
                    foreach (var light in point.GetComponentsInChildren<Light>(true)) Assert.IsFalse(light.enabled, point.name);
                    foreach (var canvas in point.GetComponentsInChildren<Canvas>(true)) Assert.IsFalse(canvas.enabled, point.name);
                }
                foreach (var marker in Object.FindObjectsByType<ProgressMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (marker.gameObject.scene != session.gameObject.scene || marker.kind != MarkerKind.Checkpoint) continue;
                    foreach (var renderer in marker.GetComponentsInChildren<Renderer>(true)) Assert.IsFalse(renderer.enabled, marker.name);
                }
            }
        }
    }
}
