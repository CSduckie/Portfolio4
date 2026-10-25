using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Review cameras are temporary. The playable camera and level are never moved.
    public static class ChildCourtyardFullReview
    {
        public const string Folder = "Documentation/Verification/ChildCourtyardFull_20261022";

        public static string ApplySignage()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit mode required.");
            var level = GameObject.Find("_MirrorWorld/Level01_Child").transform;
            Sign(level, "Section_01/Route01_Title", "THE COURTYARD", new Vector3(181, 5.3f, 38.8f), .065f);
            Sign(level, "Section_01/BuildHint", "1 UNIT BLOCKS / 1 UNIT SLOTS\nTAB > ROOM > E PICK UP\nCLICK > WASD / Q Z > CLICK", new Vector3(181, 4.6f, 38.8f), .038f);
            Sign(level, "Section_02/Route02_Title", "CLOUD GARDEN", new Vector3(236.7f, 5.7f, 38.8f), .065f);
            Sign(level, "Section_02/BubbleHint", "F / BUBBLE AROUND JAY\nA / D STEER\n3 SECOND TIMER", new Vector3(243.6f, 4.4f, 38.8f), .038f);
            Sign(level, "Section_02/SchoolHint", "E / HAND IN WAND", new Vector3(281.5f, 5.3f, 38.8f), .033f);
            EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
            if (!EditorSceneManager.SaveScene(level.gameObject.scene)) throw new InvalidOperationException("Signage save failed.");
            return "Five existing route labels styled and saved; tutorial instructions retained.";
        }

        static void Sign(Transform level, string path, string content, Vector3 position, float size)
        {
            var target = level.Find(path);
            var text = target.GetComponent<TextMesh>();
            Undo.RecordObject(target, "Position courtyard guidance");
            Undo.RecordObject(text, "Style courtyard guidance");
            target.position = position; text.text = content; text.characterSize = size;
            // The legacy GUI/Text shader consumes vertex color directly in linear rendering.
            text.color = new Color(66f / 255, 93f / 255, 102f / 255, 1).linear;
            EditorUtility.SetDirty(target); EditorUtility.SetDirty(text);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(text);
        }

        public static string Capture(string name, float x, float y, float size = 5.6f,
            int width = 1920, int height = 1080)
        {
            var session = Object.FindFirstObjectByType<GameSession>();
            if (session == null || session.sideCamera == null) throw new InvalidOperationException("Side camera missing.");
            var go = new GameObject("TemporaryChildArtReviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            camera.CopyFrom(session.sideCamera); camera.enabled = false;
            camera.transform.SetPositionAndRotation(new Vector3(x, y, 20), Quaternion.identity);
            camera.orthographic = true; camera.orthographicSize = size;
            camera.aspect = (float)width / height; camera.targetTexture = null;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.SetRenderer(1); data.renderShadows = false; data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                rt.Create(); camera.targetTexture = rt;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                var read = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                read.WaitForCompletion();
                if (read.hasError) throw new InvalidOperationException("GPU capture failed.");
                image.LoadRawTextureData(read.GetData<byte>()); image.Apply();
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, name + ".png");
                File.WriteAllBytes(path, image.EncodeToPNG()); return path;
            }
            finally
            {
                camera.targetTexture = null; Object.DestroyImmediate(image);
                rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            }
        }

        public static string CaptureAll()
        {
            Capture("Unity_01_Starting_Courtyard", 189, 3.2f);
            Capture("Unity_02_Block_Gallery", 209, 3.2f);
            Capture("Unity_03_Gallery_Descent", 226.5f, 3.2f);
            Capture("Unity_04_Second_Gate", 243, 3.2f);
            Capture("Unity_05_Cloud_Garden", 258, 3.2f);
            Capture("Unity_06_School_Entrance", 277, 4.3f);
            Capture("Unity_00_Full_Panorama", 232, 4, 8, 8100, 1200);
            return Folder;
        }
    }
}
