using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife.Tests
{
    // Suitable for the existing EditMode assembly. These inspect the actual uGUI mesh,
    // so they catch stretched apertures, gaps and endpoint holes without image tolerance.
    public sealed class StageIrisGraphicGeometryTests
    {
        private GameObject root;
        private StageIrisGraphic graphic;

        private void Create(float width, float height)
        {
            root = new GameObject("IrisGeometry_TestRoot", typeof(RectTransform));
            var parent = root.GetComponent<RectTransform>();
            parent.sizeDelta = new Vector2(width, height);
            var child = new GameObject("IrisGeometry_TestGraphic", typeof(RectTransform), typeof(CanvasRenderer));
            child.transform.SetParent(parent, false);
            graphic = child.AddComponent<StageIrisGraphic>();
            parent.ForceUpdateRectTransforms();
            graphic.rectTransform.ForceUpdateRectTransforms();
            Assert.AreEqual(width, graphic.rectTransform.rect.width, .001f);
            Assert.AreEqual(height, graphic.rectTransform.rect.height, .001f);
        }

        [TearDown] public void Cleanup()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        private Mesh Generate(Vector2 center, float aperture)
        {
            graphic.SetAperture(center, aperture);
            var mesh = new Mesh();
            using (var helper = new VertexHelper())
            {
                var populate = typeof(StageIrisGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
                Assert.IsNotNull(populate);
                populate.Invoke(graphic, new object[] { helper });
                helper.FillMesh(mesh);
            }
            return mesh;
        }

        private static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        private static bool OpaqueAt(Mesh mesh, Vector2 p)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector2 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                float ab = Cross(b - a, p - a), bc = Cross(c - b, p - b), ca = Cross(a - c, p - c);
                if ((ab >= -.001f && bc >= -.001f && ca >= -.001f) ||
                    (ab <= .001f && bc <= .001f && ca <= .001f)) return true;
            }
            return false;
        }

        [Test] public void ClosedEndpointCoversWholeScreenAndFullyOpenEndpointDrawsNothing()
        {
            Create(1920, 1080);
            Mesh mesh = Generate(new Vector2(.02f, .93f), 0f);
            try
            {
                Rect rect = graphic.rectTransform.rect;
                for (int x = 0; x < 9; x++)
                    for (int y = 0; y < 7; y++)
                    {
                        Vector2 p = new Vector2(Mathf.Lerp(rect.xMin + .01f, rect.xMax - .01f, x / 8f),
                            Mathf.Lerp(rect.yMin + .01f, rect.yMax - .01f, y / 6f));
                        Assert.IsTrue(OpaqueAt(mesh, p), "A fully closed iris must also cover its focal point and all four corners.");
                    }
                foreach (Color32 color in mesh.colors32)
                    Assert.AreEqual(new Color32(0, 0, 0, 255), color, "Loading must be hidden by opaque black, not a translucent dimmer.");
            }
            finally { Object.DestroyImmediate(mesh); }
            mesh = Generate(new Vector2(.02f, .93f), 1f);
            try { Assert.AreEqual(0, mesh.triangles.Length, "The final open state must not leave black corner remnants."); }
            finally { Object.DestroyImmediate(mesh); }
        }

        [TestCase(1920f, 1080f, .5f, .5f)]
        [TestCase(1080f, 1920f, .5f, .5f)]
        [TestCase(1920f, 1080f, .03f, .92f)]
        public void PartialApertureIsCircularInPixelsAndBlacksOutEveryPointOutsideIt(float width, float height, float x, float y)
        {
            Create(width, height);
            const float aperture = .18f;
            Rect rect = graphic.rectTransform.rect;
            Vector2 normalized = new Vector2(x, y);
            Vector2 center = new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, x), Mathf.Lerp(rect.yMin, rect.yMax, y));
            float farthestCorner = 0f;
            foreach (var corner in new[] { new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin, rect.yMax),
                new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMax) })
                farthestCorner = Mathf.Max(farthestCorner, Vector2.Distance(corner, center));
            // A few pixels tolerate the deliberately conservative polygon-cover margin.
            float expectedRadius = farthestCorner * aperture;
            Mesh mesh = Generate(normalized, aperture);
            try
            {
                Assert.IsFalse(OpaqueAt(mesh, center), "The player's focus must remain visible until the close endpoint.");
                int clearSamples = 0, blackSamples = 0;
                for (int col = 0; col <= 32; col++)
                    for (int row = 0; row <= 24; row++)
                    {
                        Vector2 p = new Vector2(Mathf.Lerp(rect.xMin + .01f, rect.xMax - .01f, col / 32f),
                            Mathf.Lerp(rect.yMin + .01f, rect.yMax - .01f, row / 24f));
                        float distance = Vector2.Distance(p, center);
                        if (distance < expectedRadius - 6f)
                        {
                            clearSamples++;
                            Assert.IsFalse(OpaqueAt(mesh, p), "Inside the pixel-space circle should remain visible at " + p);
                        }
                        else if (distance > expectedRadius + 6f)
                        {
                            blackSamples++;
                            Assert.IsTrue(OpaqueAt(mesh, p), "Outside the circle must be black, including far corners: " + p);
                        }
                    }
                Assert.Greater(clearSamples, 0);
                Assert.Greater(blackSamples, 0);
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}
