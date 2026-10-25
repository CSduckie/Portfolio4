using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Tests
{
    // Independent measurements of the user's 1104 x 511 reference, supplied 2026-10-20.
    // The later Level02/03 sizing request keeps the drawing's XY layout at .05 m/px,
    // with explicit ground-bottom, roof-thickness and standing-clearance exceptions.
    // These expectations deliberately do not import LevelFourBuilder or its constants.
    public sealed class LevelFourLayoutReferenceTests
    {
        private const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity";
        private const float Scale = .05f, UpperStart = 360f, RowJoin = 412.55f, Plane = 40f, Tolerance = .002f;
        private Scene scene;
        private bool openedPreview;
        private Transform route;

        private sealed class ReferenceRect
        {
            public readonly string path;
            public readonly int left, right, top, bottom;
            public readonly float? minimumY, maximumY;
            public ReferenceRect(string path, int left, int right, int top, int bottom,
                float? minimumY = null, float? maximumY = null)
            {
                this.path = path; this.left = left; this.right = right; this.top = top; this.bottom = bottom;
                this.minimumY = minimumY; this.maximumY = maximumY;
            }
        }

        private static readonly ReferenceRect[] Rectangles =
        {
            new ReferenceRect("01_UpperRoute/Upper_Base", 3, 889, 135, 168),
            new ReferenceRect("01_UpperRoute/Upper_FirstPlateau", 88, 187, 99, 135),
            new ReferenceRect("01_UpperRoute/Upper_SecondPlateau", 582, 611, 99, 135),
            new ReferenceRect("01_UpperRoute/Upper_ThirdPassageBase", 611, 662, 123, 135),
            new ReferenceRect("01_UpperRoute/Upper_HandoverPlateau", 797, 889, 99, 135),
            new ReferenceRect("01_UpperRoute/Upper_Island", 961, 1054, 99, 168),
            // Lower ground stops at the same -1.65 m bottom as Upper_Base, not pixel 449's -3.25 m.
            new ReferenceRect("02_LowerRoute/Lower_EntryTower_Base", 90, 154, 361, 449, -1.65f),
            new ReferenceRect("02_LowerRoute/Lower_LowIsland_Left", 245, 281, 384, 449, -1.65f),
            new ReferenceRect("02_LowerRoute/Lower_LowIsland_Right", 346, 400, 384, 449, -1.65f),
            new ReferenceRect("02_LowerRoute/Lower_RampIsland", 456, 610, 331, 449, -1.65f),
            new ReferenceRect("02_LowerRoute/Lower_FinalGround", 667, 1028, 384, 449, -1.65f),
            // The final overhead platform keeps its 2.90 m underside and uses 2.40 m thickness.
            new ReferenceRect("02_LowerRoute/Lower_DoorRoof", 667, 765, 262, 326, 2.90f, 5.30f),
            // Roofs use 1.20 m thickness; 1.92 m clearance is a world-space constraint, not scaled pixels.
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_01/PurpleRoof", 374, 425, 82, 111, 1.92f, 3.12f),
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_01/UnreadPassageBlocker_0", 374, 425, 111, 135, 0f, 1.92f),
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_02/PurpleRoof", 493, 543, 82, 111, 1.92f, 3.12f),
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_02/UnreadPassageBlocker_0", 493, 543, 111, 135, 0f, 1.92f),
            // Retain the third passage's staggered horizontal footprint and .60 m floor.
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_03/PurpleRoof", 627, 667, 82, 112, 2.52f, 3.72f),
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_03/UnreadPassageBlocker_0", 611, 627, 99, 123, .60f, 2.52f),
            new ReferenceRect("01_UpperRoute/Upper_HiddenPassage_03/UnreadPassageBlocker_1", 627, 662, 112, 123, .60f, 2.52f),
            // Fourth clearance is measured from the incoming 1.80 m island, not its lower 1.15 m floor.
            new ReferenceRect("02_LowerRoute/Lower_HiddenPassage_04/PurpleRoof", 90, 154, 294, 331, 3.72f, 4.92f),
            new ReferenceRect("02_LowerRoute/Lower_HiddenPassage_04/UnreadPassageBlocker_0", 90, 154, 331, 361, 1.15f, 3.72f)
        };
        private static readonly string[] FixedSlopes =
        { "Upper_FirstAscent", "Upper_FirstDescent", "Upper_SecondAscent", "Upper_FinalAscent" };

        [OneTimeSetUp] public void ReadSavedSceneWithoutReplacingEditorWork()
        {
            Assert.IsFalse(Application.isPlaying, "Reference geometry must be checked in Edit mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                Assert.IsFalse(open.isDirty, "Save your scene explicitly before running this read-only check: " + open.path);
                if (open.path == ScenePath && open.isLoaded) scene = open;
            }
            if (!scene.IsValid())
            {
                // A preview does not replace or activate any of the user's open scenes.
                scene = EditorSceneManager.OpenPreviewScene(ScenePath);
                openedPreview = true;
            }
            Assert.IsTrue(scene.IsValid() && scene.isLoaded);
            route = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(value => value.name == "Level04_Elder");
            Assert.IsNotNull(route, "The actual saved Level04 route is required.");
        }

        [OneTimeTearDown] public void CloseOnlyThePreviewOpenedByThisFixture()
        {
            if (openedPreview && scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        private T At<T>(string path) where T : Component
        {
            var target = route.Find(path);
            Assert.IsNotNull(target, path);
            var value = target.GetComponent<T>();
            Assert.IsNotNull(value, path + " must retain its authored component " + typeof(T).Name);
            return value;
        }

        private static Vector3 Pixel(bool lower, float x, float y, float z = Plane)
        { return new Vector3((lower ? RowJoin : UpperStart) + (x - (lower ? 90 : 3)) * Scale,
            ((lower ? 384 : 135) - y) * Scale, z); }

        private static Bounds GeometryBounds(Collider collider)
        {
            var box = collider as BoxCollider;
            var bounds = new Bounds(collider.transform.position, Vector3.zero);
            if (box != null)
            {
                bounds.center = box.transform.TransformPoint(box.center);
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                            bounds.Encapsulate(box.transform.TransformPoint(box.center +
                                Vector3.Scale(box.size * .5f, new Vector3(x, y, z))));
                return bounds;
            }
            var mesh = collider as MeshCollider;
            Assert.IsNotNull(mesh, "Unexpected terrain collider type: " + collider.name);
            Assert.IsNotNull(mesh.sharedMesh);
            var vertices = mesh.sharedMesh.vertices;
            Assert.Greater(vertices.Length, 0);
            bounds = new Bounds(mesh.transform.TransformPoint(vertices[0]), Vector3.zero);
            foreach (var vertex in vertices) bounds.Encapsulate(mesh.transform.TransformPoint(vertex));
            return bounds;
        }

        private static void Near(Vector3 expected, Vector3 actual, string message)
        { Assert.LessOrEqual(Vector3.Distance(expected, actual), Tolerance, message + "; actual=" + actual); }

        private IEnumerable<Collider> TerrainColliders()
        {
            return route.GetComponentsInChildren<Collider>(true).Where(collider => !collider.isTrigger &&
                collider.GetComponentInParent<AdultDraggableBlock>() == null &&
                collider.GetComponentInParent<HitSwitch>() == null && collider.GetComponentInParent<LockedDoor>() == null);
        }

        [Test] public void SavedSolidRectanglesMatchReferenceScaleAndExplicitDimensionExceptions()
        {
            foreach (var reference in Rectangles)
            {
                var box = At<BoxCollider>(reference.path);
                Assert.IsTrue(box.enabled, reference.path);
                Assert.IsFalse(box.isTrigger, reference.path);
                bool lower = reference.path.StartsWith("02_");
                Bounds bounds = GeometryBounds(box);
                var minimum = Pixel(lower, reference.left, reference.bottom, 39);
                var maximum = Pixel(lower, reference.right, reference.top, 41);
                if (reference.minimumY.HasValue) minimum.y = reference.minimumY.Value;
                if (reference.maximumY.HasValue) maximum.y = reference.maximumY.Value;
                Near(minimum, bounds.min, reference.path + " minimum");
                Near(maximum, bounds.max, reference.path + " maximum");
                Assert.Less(Quaternion.Angle(Quaternion.identity, box.transform.rotation), .01f, reference.path);
            }
            var expected = new HashSet<Collider>(Rectangles.Select(value => At<BoxCollider>(value.path)));
            foreach (string name in FixedSlopes) expected.Add(At<MeshCollider>("01_UpperRoute/" + name));
            CollectionAssert.AreEquivalent(expected, TerrainColliders().ToArray(),
                "No unreferenced floors, boundary walls, connector slabs, or extra terrain may be added.");
        }

        [Test] public void ExactlyFourFixedSlopesKeepTheDrawnTrianglesWithoutAddedDescents()
        {
            var meshes = route.GetComponentsInChildren<MeshCollider>(true);
            CollectionAssert.AreEquivalent(FixedSlopes, meshes.Select(value => value.name).ToArray());
            AssertTriangle("Upper_FirstAscent", new Vector2(51, 135), new Vector2(88, 135), new Vector2(88, 99));
            AssertTriangle("Upper_FirstDescent", new Vector2(187, 135), new Vector2(224, 135), new Vector2(187, 99));
            AssertTriangle("Upper_SecondAscent", new Vector2(546, 135), new Vector2(582, 135), new Vector2(582, 99));
            AssertTriangle("Upper_FinalAscent", new Vector2(760, 135), new Vector2(797, 135), new Vector2(797, 99));
        }

        private void AssertTriangle(string name, params Vector2[] pixels)
        {
            var mesh = At<MeshCollider>("01_UpperRoute/" + name);
            var expected = pixels.Select(pixel => (Vector2)Pixel(false, pixel.x, pixel.y)).ToArray();
            var actual = mesh.sharedMesh.vertices.Select(vertex => mesh.transform.TransformPoint(vertex)).ToArray();
            foreach (Vector3 vertex in actual)
            {
                Assert.IsTrue(expected.Any(point => Vector2.Distance(point, vertex) <= Tolerance), name + ": unexpected vertex " + vertex);
                Assert.AreEqual(1f, Mathf.Abs(vertex.z - Plane), Tolerance, name + ": extrusion depth");
            }
            foreach (Vector2 corner in expected)
                Assert.IsTrue(actual.Any(vertex => Vector2.Distance(corner, vertex) <= Tolerance), name + ": missing reference corner");
        }

        [Test] public void RowBreakJoinsUpperRightDirectlyToLowerLeftOnTheSameBaseline()
        {
            Near(new Vector3(UpperStart, 0, Plane), At<Transform>("01_UpperRoute").position, "Upper reference origin");
            Near(new Vector3(RowJoin, 0, Plane), At<Transform>("02_LowerRoute").position, "Wrapped lower reference origin");
            var island = GeometryBounds(At<BoxCollider>("01_UpperRoute/Upper_Island"));
            var tower = GeometryBounds(At<BoxCollider>("02_LowerRoute/Lower_EntryTower_Base"));
            Assert.AreEqual(island.max.x, tower.min.x, Tolerance, "The page wrap has no extra horizontal route length.");
            Assert.AreEqual(RowJoin, island.max.x, Tolerance);
            Assert.AreEqual(GeometryBounds(At<BoxCollider>("01_UpperRoute/Upper_Base")).max.y,
                GeometryBounds(At<BoxCollider>("02_LowerRoute/Lower_FinalGround")).max.y, Tolerance);
            string[] forbidden = { "Upper_SecondDescent", "UpperToLower_ContinuousDescent", "03_UpperRightToLowerLeft", "LeftBoundary", "RightBoundary" };
            Assert.IsFalse(route.GetComponentsInChildren<Transform>(true).Any(value => forbidden.Contains(value.name)),
                "Neither the drawing's vertical step nor its row wrap may be replaced with invented terrain.");
        }

        [Test] public void ProjectionGapsAndCrossedOrangeCutoutRemainEmptyForTheirFullDepth()
        {
            AssertEmpty(false, 889, 961, 99, 168);
            AssertEmpty(true, 154, 245, 294, 449);
            AssertEmpty(true, 281, 346, 384, 449);
            AssertEmpty(true, 400, 456, 331, 449);
            AssertEmpty(true, 610, 667, 262, 449);
        }

        private void AssertEmpty(bool lower, float left, float right, float top, float bottom)
        {
            var min = Pixel(lower, left, bottom, 39) + Vector3.one * Tolerance;
            var max = Pixel(lower, right, top, 41) - Vector3.one * Tolerance;
            var hole = new Bounds((min + max) * .5f, max - min);
            foreach (var collider in TerrainColliders())
                Assert.IsFalse(hole.Intersects(GeometryBounds(collider)),
                    "Reference hole " + left + ".." + right + " is filled by " + collider.name);
        }

        [Test] public void FourHiddenPassagesRetainSeparateBlockersAndVisualOnlyRevealedMarkers()
        {
            var hidden = route.GetComponentsInChildren<ElderHiddenRoute>(true);
            Assert.AreEqual(4, hidden.Length);
            CollectionAssert.AreEquivalent(new[] { "Upper_HiddenPassage_01", "Upper_HiddenPassage_02", "Upper_HiddenPassage_03", "Lower_HiddenPassage_04" },
                hidden.Select(value => value.name).ToArray());
            Assert.AreEqual(4, hidden.Select(value => value.routeId).Distinct().Count());
            foreach (var passage in hidden)
            {
                Assert.IsNotNull(passage.session);
                Assert.AreEqual(scene, passage.session.gameObject.scene);
                Assert.AreEqual("elder_book_clue", passage.requiredClueId);
                Assert.IsNotEmpty(passage.routeId);
                Assert.AreEqual(passage.name == "Upper_HiddenPassage_03" ? 2 : 1, passage.closedBlockers.Length);
                Assert.IsNotNull(passage.routeRoot);
                Assert.IsFalse(passage.routeRoot.activeSelf, passage.name);
                Assert.IsEmpty(passage.routeRoot.GetComponentsInChildren<Collider>(true), "Revealed marks must not add supporting geometry.");
                foreach (var blocker in passage.closedBlockers)
                {
                    Assert.IsNotNull(blocker);
                    Assert.IsTrue(blocker.activeSelf);
                    Assert.IsTrue(blocker.transform.IsChildOf(passage.transform));
                    Assert.AreNotSame(passage.routeRoot, blocker);
                    Assert.IsTrue(blocker.GetComponent<BoxCollider>().enabled);
                }
            }
        }

        [Test] public void SharedPlatformDimensionsRetainWorldSpaceClearanceAndThinRoofs()
        {
            string[] ground = { "01_UpperRoute/Upper_Base", "01_UpperRoute/Upper_Island",
                "02_LowerRoute/Lower_EntryTower_Base", "02_LowerRoute/Lower_LowIsland_Left",
                "02_LowerRoute/Lower_LowIsland_Right", "02_LowerRoute/Lower_RampIsland", "02_LowerRoute/Lower_FinalGround" };
            foreach (string path in ground)
                Assert.AreEqual(-1.65f, GeometryBounds(At<BoxCollider>(path)).min.y, Tolerance, path + ": common ground bottom");
            Assert.AreEqual(1.65f, GeometryBounds(At<BoxCollider>("01_UpperRoute/Upper_Base")).size.y, Tolerance);
            Assert.AreEqual(1.65f, GeometryBounds(At<BoxCollider>("02_LowerRoute/Lower_FinalGround")).size.y, Tolerance);

            string[] passages = { "01_UpperRoute/Upper_HiddenPassage_01", "01_UpperRoute/Upper_HiddenPassage_02",
                "01_UpperRoute/Upper_HiddenPassage_03", "02_LowerRoute/Lower_HiddenPassage_04" };
            string[] supports = { "01_UpperRoute/Upper_Base", "01_UpperRoute/Upper_Base",
                "01_UpperRoute/Upper_ThirdPassageBase", "01_UpperRoute/Upper_Island" };
            for (int i = 0; i < passages.Length; i++)
            {
                var roof = GeometryBounds(At<BoxCollider>(passages[i] + "/PurpleRoof"));
                var support = GeometryBounds(At<BoxCollider>(supports[i]));
                Assert.AreEqual(1.20f, roof.size.y, Tolerance, passages[i] + ": common roof thickness");
                Assert.AreEqual(1.92f, roof.min.y - support.max.y, Tolerance,
                    passages[i] + ": retain standing clearance, measured from the higher incoming island for passage 4");
                foreach (var blocker in At<ElderHiddenRoute>(passages[i]).closedBlockers)
                    Assert.AreEqual(roof.min.y, GeometryBounds(blocker.GetComponent<BoxCollider>()).max.y, Tolerance,
                        passages[i] + ": a resized blocker must still seal the entire passage to the roof");
            }
            Assert.AreEqual(2.40f, GeometryBounds(At<BoxCollider>("02_LowerRoute/Lower_DoorRoof")).size.y, Tolerance);
        }

        [Test] public void FinalDoorKeepsOneCompleteRoofWithoutASwitchShaft()
        {
            var roof = At<BoxCollider>("02_LowerRoute/Lower_DoorRoof");
            Bounds bounds = GeometryBounds(roof);
            Near(new Vector3(Pixel(true, 667, 326).x, 2.90f, 39), bounds.min, "Complete roof minimum");
            Near(new Vector3(Pixel(true, 765, 262).x, 5.30f, 41), bounds.max, "Complete roof maximum");
            Assert.IsTrue(bounds.Contains(Pixel(true, 741, 294)), "The roof underneath the diamond is solid, not a cut-out shaft.");
            var diamond = At<HitSwitch>("02_LowerRoute/ElderDoorDiamond");
            Assert.AreEqual(Pixel(true, 741, 263).x, diamond.transform.position.x, Tolerance);
            Assert.AreEqual(5.25f, diamond.transform.position.y, Tolerance, "The lock remains .05 m below the resized roof top.");
            Assert.Less(diamond.transform.position.z, bounds.min.z, "The switch must sit in front of the intact roof.");
            var door = At<LockedDoor>("02_LowerRoute/ElderFinalDoor");
            Assert.AreSame(door, diamond.doors.Single());
            var doorBounds = GeometryBounds(door.solidCollider);
            Assert.AreEqual(.30f, doorBounds.size.x, Tolerance, "Use the shared door width instead of shrinking the interaction target.");
            Assert.AreEqual(Pixel(true, 760, 384).x, doorBounds.center.x, Tolerance);
            Assert.AreEqual(-.10f, doorBounds.min.y, Tolerance);
            Assert.AreEqual(3.00f, doorBounds.max.y, Tolerance);
        }
    }
}
