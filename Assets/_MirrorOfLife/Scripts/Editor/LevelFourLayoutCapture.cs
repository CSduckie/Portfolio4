using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    /// <summary>Photographs the real scene meshes. Diagnostic colors never persist in the scene.</summary>
    public static class LevelFourLayoutCapture
    {
        public const string Folder = "Documentation/Verification/ElderScale_20261020";
        public const string PagesFolder = "Assets/_MirrorOfLife/Art/Level04BookPages";

        public static string Capture()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != LevelFourBuilder.ScenePath || EditorApplication.isPlaying)
                throw new InvalidOperationException("Capture the corrected Level04 in Edit mode.");
            var route = GameObject.Find("_MirrorWorld/Level04_Elder").transform;
            Directory.CreateDirectory(Folder); Directory.CreateDirectory(PagesFolder);
            var renderers = route.GetComponentsInChildren<Renderer>(true);
            var layers = renderers.Select(r => r.gameObject.layer).ToArray();
            var enabled = renderers.Select(r => r.enabled).ToArray();
            var materials = renderers.Select(r => r.sharedMaterials).ToArray();
            var terrain = Make(new Color32(223, 218, 255, 255));
            var ramp = Make(new Color32(99, 151, 248, 255));
            var orange = Make(new Color32(247, 213, 173, 255));
            var red = Make(new Color32(255, 91, 100, 255));
            try
            {
                foreach (var r in renderers) r.gameObject.layer = 31;
                Shot(Folder + "/01_Unity_Actual_Continuous.png", new Vector2((LevelFourBuilder.StartX + LevelFourBuilder.RouteEndX) * .5f, 3),
                    2200, 300, (LevelFourBuilder.RouteEndX - LevelFourBuilder.StartX) * .55f);
                foreach (var r in renderers)
                {
                    if (r is LineRenderer || r.GetComponent<TextMesh>() != null || r.name == "Marker" ||
                        r.name == "MemoryPedestal" || r.name == "EndMarker") { r.enabled = false; continue; }
                    r.sharedMaterial = r.name.StartsWith("UnreadPassageBlocker") ? orange :
                        r.name == "Diamond" || r.name == "ElderFinalDoor" ? red :
                        r.name.Contains("Ascent") || r.name.Contains("Descent") || r.name == "SlopingSurface" ? ramp : terrain;
                }
                foreach (var r in renderers) r.gameObject.layer = r.transform.IsChildOf(route.Find("01_UpperRoute")) ? 31 : 0;
                Shot(Folder + "/02_Unity_Upper_Diagnostic.png", UpperPoint(552, 130), 2208, 480, 1104 * LevelFourBuilder.PixelX * .5f);
                foreach (var r in renderers) r.gameObject.layer = r.transform.IsChildOf(route.Find("02_LowerRoute")) ? 31 : 0;
                Shot(Folder + "/03_Unity_Lower_Diagnostic.png", LowerPoint(552, 350), 2208, 480, 1104 * LevelFourBuilder.PixelX * .5f);
                foreach (var r in renderers) r.gameObject.layer = 31;
                Shot(Folder + "/04_Unity_Continuous_Diagnostic.png", new Vector2((LevelFourBuilder.StartX + LevelFourBuilder.RouteEndX) * .5f, 3),
                    2200, 300, (LevelFourBuilder.RouteEndX - LevelFourBuilder.StartX) * .55f);
                var routes = route.GetComponentsInChildren<ElderHiddenRoute>(true)
                    .OrderBy(h => h.closedBlockers.Min(b => b.GetComponent<Renderer>().bounds.min.x)).ToArray();
                for (int i = 0; i < routes.Length; i++)
                {
                    var bounds = routes[i].closedBlockers[0].GetComponent<Renderer>().bounds;
                    foreach (var block in routes[i].closedBlockers) bounds.Encapsulate(block.GetComponent<Renderer>().bounds);
                    Shot(PagesFolder + "/Passage_0" + (i + 1) + ".png", new Vector2(bounds.center.x, bounds.center.y), 960, 600, 6.25f);
                }
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++)
                { renderers[i].gameObject.layer = layers[i]; renderers[i].enabled = enabled[i]; renderers[i].sharedMaterials = materials[i]; }
                Object.DestroyImmediate(terrain); Object.DestroyImmediate(ramp); Object.DestroyImmediate(orange); Object.DestroyImmediate(red);
            }
            AssetDatabase.Refresh();
            // Preserve the photographed aspect ratio instead of rounding 960x600 to power-of-two dimensions.
            for (int i = 1; i <= 4; i++)
            {
                string path = PagesFolder + "/Passage_0" + i + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && (importer.npotScale != TextureImporterNPOTScale.None || importer.mipmapEnabled))
                {
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
            }
            var clue = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ElderBookClue>(true)).Single();
            clue.pages = Enumerable.Range(1, 4).Select(i => new ElderBookPage
            {
                screenshot = AssetDatabase.LoadAssetAtPath<Texture2D>(PagesFolder + "/Passage_0" + i + ".png"),
                title = "Hidden passage " + i.ToString("00"),
                caption = "Remember this place. After finishing the book, click its outlined block in the mirror world. Wait for it to fade before walking through."
            }).ToArray();
            EditorUtility.SetDirty(clue);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return Path.GetFullPath(Folder);
        }

        private static Vector2 UpperPoint(float x, float y)
        { return new Vector2(LevelFourBuilder.StartX + (x - 3) * LevelFourBuilder.PixelX, (135 - y) * LevelFourBuilder.PixelY); }
        private static Vector2 LowerPoint(float x, float y)
        { return new Vector2(LevelFourBuilder.LowerStartX + (x - 90) * LevelFourBuilder.PixelX, (384 - y) * LevelFourBuilder.PixelY); }
        private static Material Make(Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", color); return m;
        }
        private static void Shot(string path, Vector2 center, int width, int height, float halfWidth)
        {
            var go = new GameObject("Level04_ProofCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>(); camera.enabled = false;
            camera.transform.position = new Vector3(center.x, center.y, LevelFourBuilder.PlaneZ - 30);
            camera.orthographic = true; camera.orthographicSize = halfWidth * height / width;
            camera.aspect = (float)width / height; camera.nearClipPlane = .1f; camera.farClipPlane = 60;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color32(242, 242, 242, 255);
            camera.cullingMask = 1 << 31; camera.allowHDR = false; camera.allowMSAA = false;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                texture.Create(); camera.targetTexture = texture;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                var readback = AsyncGPUReadback.Request(texture, 0, TextureFormat.RGBA32);
                readback.WaitForCompletion();
                if (readback.hasError) throw new InvalidOperationException("GPU capture failed for " + path);
                image.LoadRawTextureData(readback.GetData<byte>()); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null;
                Object.DestroyImmediate(image); texture.Release(); Object.DestroyImmediate(texture); Object.DestroyImmediate(go);
            }
        }
    }
}
