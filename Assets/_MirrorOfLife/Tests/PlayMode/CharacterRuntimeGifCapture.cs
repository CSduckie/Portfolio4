using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Manual media capture only. Scene actors, physics and Animator run normally;
    // only movement input and a temporary close-up camera are controlled here.
    public sealed class CharacterRuntimeGifCapture
    {
        const float Step = .05f;
        const string Output = "Documentation/Verification/CharacterRuntimeGif_20261017";
        Camera captureCamera;
        RenderTexture target;
        Texture2D pixels;
        float previousCaptureDelta;
        bool previousBackground;

        [UnityTest, Explicit("Manual recording of the three production character prefabs")]
        public IEnumerator RecordProductionCharacters()
        {
            previousCaptureDelta = Time.captureDeltaTime;
            previousBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.captureDeltaTime = Step;
            string[] scenes = { "Level1TestScene", "Level02", "Level03" };
            string[] names = { "Son", "SchoolBoy", "Father" };
            for (int stage = 0; stage < scenes.Length; stage++)
            {
                yield return SceneManager.LoadSceneAsync(scenes[stage]);
                yield return null;
                yield return null;
                var session = Object.FindFirstObjectByType<GameSession>();
                var motor = session.side;
                var visual = motor.GetComponent<SideCharacterVisual>();
                var animator = visual.animator;
                motor.enabled = false;
                session.enabled = false;
                session.room.enabled = false;
                session.transition.enabled = false;
                session.checkpoints.interactor.enabled = false;
                if (session.sideInteractor != null) session.sideInteractor.enabled = false;
                session.CompleteTransition(WorldMode.Side);
                for (int i = 0; i < 12; i++) { motor.Tick(0, false, Step); yield return null; }
                Assert.IsTrue(motor.Grounded, scenes[stage] + " spawn is unsupported");

                captureCamera = new GameObject("RuntimeGif_CloseupCamera").AddComponent<Camera>();
                captureCamera.CopyFrom(session.sideCamera);
                // Keep world-space help labels out of the close-up recording only.
                foreach (var label in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (label.GetComponent<TextMesh>() != null || label.GetComponent("TextMeshPro") != null)
                        label.gameObject.layer = 31;
                captureCamera.cullingMask &= ~(1 << 31);
                captureCamera.orthographic = true;
                captureCamera.orthographicSize = 1.8f;
                captureCamera.rect = new Rect(0, 0, 1, 1);
                captureCamera.aspect = 1.6f;
                captureCamera.clearFlags = CameraClearFlags.SolidColor;
                captureCamera.transform.rotation = Quaternion.identity;
                target = new RenderTexture(640, 400, 24, RenderTextureFormat.ARGB32);
                target.Create();
                captureCamera.targetTexture = target;
                captureCamera.enabled = true;
                pixels = new Texture2D(640, 400, TextureFormat.RGB24, false);
                var directory = Path.GetFullPath(Path.Combine(Output, names[stage]));
                Directory.CreateDirectory(directory);
                var log = new List<string> { "frame,x,y,grounded,verticalSpeed,state,normalizedTime,leftKneeAngle" };
                var knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                for (int frame = 0; frame < 150; frame++)
                {
                    float input = 0;
                    // Stay on the real, safe starting platform in all three levels.
                    if (frame >= 20 && frame < 42 && motor.transform.position.x < 184.4f) input = 1;
                    if (frame >= 50 && frame < 76 && motor.transform.position.x > 181.4f) input = -1;
                    if (frame >= 82 && frame < 96 && motor.transform.position.x < 182.7f) input = 1;
                    if (frame == 103)
                    {
                        if (session.Profile.AllowedJumps == 0) motor.ApplyUpdraft(5f);
                        else Assert.IsTrue(motor.TryJump(), scenes[stage] + " jump failed");
                    }
                    motor.Tick(input, false, Step);
                    captureCamera.transform.position = new Vector3(motor.transform.position.x, 1.6f, 30f);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    var oldActive = RenderTexture.active;
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, 640, 400), 0, 0, false);
                    pixels.Apply(false);
                    RenderTexture.active = oldActive;
                    File.WriteAllBytes(Path.Combine(directory, "frame_" + frame.ToString("0000") + ".png"), pixels.EncodeToPNG());
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    string stateName = state.IsName("Idle") ? "Idle" : state.IsName("Run") ? "Run" : state.IsName("Jump") ? "Jump" : state.IsName("Fall") ? "Fall" : state.shortNameHash.ToString();
                    var p = motor.transform.position;
                    log.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0},{1:F4},{2:F4},{3},{4:F4},{5},{6:F4},{7:F4}", frame,p.x,p.y,motor.Grounded,motor.VerticalSpeed,stateName,state.normalizedTime,knee.localEulerAngles.x));
                }
                File.WriteAllLines(Path.Combine(directory, "runtime.csv"), log);
                Assert.IsTrue(motor.Grounded, scenes[stage] + " did not land");
                ReleaseCamera();
                Debug.Log("Runtime GIF frames saved: " + scenes[stage] + " / " + names[stage]);
            }
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            ReleaseCamera();
            Time.captureDeltaTime = previousCaptureDelta;
            Application.runInBackground = previousBackground;
            yield return null;
        }

        void ReleaseCamera()
        {
            if (captureCamera != null) { captureCamera.targetTexture = null; Object.Destroy(captureCamera.gameObject); }
            if (target != null) { target.Release(); Object.Destroy(target); }
            if (pixels != null) Object.Destroy(pixels);
            captureCamera = null;
            target = null;
            pixels = null;
        }
    }
}
