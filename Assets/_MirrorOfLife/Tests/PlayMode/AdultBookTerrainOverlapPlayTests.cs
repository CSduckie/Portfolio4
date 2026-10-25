using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Separate side-plane fixtures isolate the new terrain allowance. Every book
    // projection still comes from the authored physical source and ConfirmPlacement.
    public sealed class AdultBookTerrainOverlapPlayTests
    {
        private const float PlaneZ = 110f, Step = .01f;
        private GameSession session;
        private RoomInteractor user;
        private CarryableBlock book;
        private GameObject fixture;
        private readonly Vector2 center = new Vector2(220f, 4f);

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            user = session.checkpoints.interactor; user.enabled = session.sideInteractor.enabled = false;
            session.projection.enabled = false; // Advance gravity explicitly below.
            book = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            fixture = new GameObject("BookTerrainOverlap_TestFixture");
            Cube("LowerSafetyFloor", new Vector3(220f, -.5f, PlaneZ), new Vector3(40, 1, 4));
            session.side.Teleport(new Vector3(210f, .06f, PlaneZ));
            session.CompleteTransition(WorldMode.Room);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (user != null) user.ReturnHeld();
            if (session != null) session.CompleteTransition(WorldMode.Room);
            if (fixture != null) Object.Destroy(fixture);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private BoxCollider Cube(string name, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(fixture.transform); go.transform.position = position; go.transform.localScale = size;
            Physics.SyncTransforms(); return go.GetComponent<BoxCollider>();
        }

        private IEnumerator Begin(CarryableBlock source)
        {
            Assert.IsTrue(source.GetComponent<LabInteractable>().Interact(user));
            Assert.IsTrue(user.BeginPlacement());
            yield return null; yield return null;
            session.presentation.SyncMirrorView();
        }

        private List<Vector2> Pose(CarryableBlock source, Vector2 target, float angle = 0)
        {
            var surface = session.projection.mirrorSurface;
            Vector3 viewport = session.sideCamera.WorldToViewportPoint(new Vector3(target.x, target.y, PlaneZ));
            Rect crop = MirrorTransition.FitView(surface.lossyScale.x / surface.lossyScale.y, session.sideCamera.aspect);
            Vector3 local = new Vector3((viewport.x - crop.x) / crop.width - .5f,
                (viewport.y - crop.y) / crop.height - .5f, 0);
            Assert.That(local.x, Is.InRange(-.499f, .499f)); Assert.That(local.y, Is.InRange(-.499f, .499f));
            source.transform.SetPositionAndRotation(surface.TransformPoint(local) - surface.forward * 1.5f,
                surface.rotation * Quaternion.Euler(0, 0, angle));
            Physics.SyncTransforms();
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(source.GetComponent<LabInteractable>(), out hull));
            Assert.Less(Vector2.Distance(AdultBookTestFlow.Center(hull), target), .005f);
            return hull;
        }

        private ProjectedBlockGravity ConfirmAndEnter()
        {
            Assert.IsTrue(user.ConfirmPlacement(), session.Message);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult); Assert.IsNotNull(motion);
            session.roomCamera.transform.rotation = session.projection.mirrorSurface.rotation;
            Assert.IsTrue(session.projection.PrepareEntry(), session.Message);
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(motion.Platform.solid.enabled); return motion;
        }

        private static void AssertEmbedded(Collider projection, Collider terrain)
        {
            Vector3 direction; float depth;
            Assert.IsTrue(Physics.ComputePenetration(projection, projection.transform.position, projection.transform.rotation,
                terrain, terrain.transform.position, terrain.transform.rotation, out direction, out depth));
            Assert.Greater(depth, .003f, "The fixture must prove genuine overlap, not merely touching faces.");
        }

        [UnityTest] public IEnumerator EmbeddedTerrainSupportsTheConfirmedBookAndDisablingItRestoresGravity()
        {
            var terrain = Cube("PlainTerrainAnchor", new Vector3(220, 3.5f, PlaneZ), new Vector3(2, 1, 2));
            yield return Begin(book); var hull = Pose(book, center);
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason), reason);
            var motion = ConfirmAndEnter(); AssertEmbedded(motion.Platform.solid, terrain);
            Vector3 placed = motion.transform.position;
            for (int i = 0; i < 250; i++) session.projection.TickGravity(Step);
            Assert.IsTrue(motion.IsSettled); Assert.IsFalse(motion.IsExpired);
            Assert.Less(Vector3.Distance(placed, motion.transform.position), .001f,
                "Allowed initial overlap must not eject the book or keep sinking it into terrain.");

            terrain.enabled = false;
            for (int i = 0; i < 400; i++) session.projection.TickGravity(Step);
            Assert.Less(motion.transform.position.y, placed.y - 1f, "Losing the embedded support must resume gravity.");
            Assert.IsTrue(motion.IsSettled); Assert.IsFalse(motion.IsExpired);
            Assert.That(motion.Platform.solid.bounds.min.y, Is.InRange(-.005f, .035f));
        }

        [UnityTest] public IEnumerator MovingAnInitiallyStaticAnchorCannotCarryAPermanentlyEmbeddedBook()
        {
            var terrain = Cube("InitiallyStaticAnchor", new Vector3(220, 3.5f, PlaneZ), new Vector3(2, 1, 2));
            yield return Begin(book); Pose(book, center);
            var motion = ConfirmAndEnter(); session.projection.TickGravity(Step);
            Assert.IsTrue(motion.IsSettled); float x = motion.transform.position.x, y = motion.transform.position.y;
            terrain.transform.position += Vector3.right * 15f; Physics.SyncTransforms();
            for (int i = 0; i < 400; i++) session.projection.TickGravity(Step);
            Assert.AreEqual(x, motion.transform.position.x, .001f);
            Assert.Less(motion.transform.position.y, y - 1f);
            Assert.IsTrue(motion.IsSettled); Assert.IsFalse(motion.IsExpired);
        }

        [UnityTest] public IEnumerator TerrainAllowancePreservesPlayerMechanismAndOtherBookExclusion()
        {
            Cube("PlainTerrainAnchor", new Vector3(220, 3.5f, PlaneZ), new Vector3(2, 1, 2));
            yield return Begin(book); var hull = Pose(book, center); var prop = book.GetComponent<LabInteractable>();
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, prop, hull, out reason), reason);
            session.side.Teleport(new Vector3(center.x, center.y - .5f, PlaneZ));
            Assert.IsFalse(ProjectedPlacementValidator.CanPlace(session, prop, hull, out reason));
            StringAssert.Contains("Jay", reason);
            session.side.Teleport(new Vector3(210, .06f, PlaneZ));

            var mechanisms = new Collider[] {
                Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None).First().solidCollider,
                session.adultMouse.targets[0].solid,
                session.adultSuitcase.inventorySuitcase.solid,
                Object.FindFirstObjectByType<AdultBreakableGlass>().solidColliders[0],
                Object.FindFirstObjectByType<AdultBossInteraction>().blockerColliders[0]
            };
            foreach (var obstacle in mechanisms)
            {
                bool active = obstacle.gameObject.activeSelf, enabled = obstacle.enabled;
                Vector3 original = obstacle.transform.position;
                try
                {
                    obstacle.gameObject.SetActive(true); obstacle.enabled = true; Physics.SyncTransforms();
                    obstacle.transform.position += new Vector3(center.x, center.y, PlaneZ) - obstacle.bounds.center;
                    Physics.SyncTransforms();
                    Assert.IsFalse(ProjectedPlacementValidator.CanPlace(session, prop, hull, out reason),
                        "The terrain allowance must not admit " + obstacle.name);
                }
                finally
                {
                    obstacle.transform.position = original; obstacle.enabled = enabled;
                    obstacle.gameObject.SetActive(active); Physics.SyncTransforms();
                }
            }
            Assert.IsTrue(user.ConfirmPlacement(), session.Message);
            var second = AdultBookTestFlow.Book(session, "BookProjector_Islands");
            yield return Begin(second); var secondHull = Pose(second, center);
            Assert.IsFalse(ProjectedPlacementValidator.CanPlace(session, second.GetComponent<LabInteractable>(), secondHull, out reason));
            StringAssert.Contains("another placed block", reason);
        }

        [UnityTest] public IEnumerator OrdinaryBlocksStillRejectTerrainAndEntryRechecksAChangedDoor()
        {
            Cube("PlainTerrainAnchor", new Vector3(220, 3.5f, PlaneZ), new Vector3(2, 1, 2));
            yield return Begin(book); var hull = Pose(book, center); string reason;
            var settings = book.GetComponent<BookProjectionSource>(); settings.enabled = false;
            Assert.IsFalse(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason),
                "Without the optional book component, the original strict terrain rule must remain.");
            settings.enabled = true;
            Assert.IsTrue(user.ConfirmPlacement(), session.Message);
            var obstacle = Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None).First().solidCollider;
            Vector3 original = obstacle.transform.position;
            try
            {
                obstacle.transform.position += new Vector3(center.x, center.y, PlaneZ) - obstacle.bounds.center;
                Physics.SyncTransforms(); session.roomCamera.transform.rotation = session.projection.mirrorSurface.rotation;
                Assert.IsFalse(session.projection.PrepareEntry(), "A door occupying a previously confirmed book must still block entry.");
                Assert.IsFalse(session.projection.IsPending);
                obstacle.transform.position = original; Physics.SyncTransforms();
                Assert.IsTrue(session.projection.PrepareEntry(), "After the door clears, the book's own published collider must not reject entry. " + session.Message);
                session.projection.CancelEntry();
            }
            finally { obstacle.transform.position = original; Physics.SyncTransforms(); }
        }

        private static float UpperSurface(IList<Vector2> hull, float x)
        {
            float highest = float.NegativeInfinity;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
                if (Mathf.Abs(a.x - b.x) < .00001f || x < Mathf.Min(a.x, b.x) || x > Mathf.Max(a.x, b.x)) continue;
                highest = Mathf.Max(highest, Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x)));
            }
            Assert.IsFalse(float.IsInfinity(highest)); return highest;
        }

        [UnityTest] public IEnumerator ABookEmbeddedInBothLandingsRemainsAWalkableSlope()
        {
            yield return Begin(book); var hull = Pose(book, new Vector2(220, 3), 15f);
            float left = hull.Min(p => p.x), right = hull.Max(p => p.x);
            float leftEnd = left + .6f, rightStart = right - .6f;
            float leftTop = UpperSurface(hull, leftEnd), rightTop = UpperSurface(hull, rightStart);
            var leftLanding = Cube("LeftTerrainLanding", new Vector3(leftEnd - 2f, leftTop - .5f, PlaneZ), new Vector3(4, 1, 3));
            var rightLanding = Cube("RightTerrainLanding", new Vector3(rightStart + 2f, rightTop - .5f, PlaneZ), new Vector3(4, 1, 3));
            var motion = ConfirmAndEnter();
            AssertEmbedded(motion.Platform.solid, leftLanding); AssertEmbedded(motion.Platform.solid, rightLanding);
            session.side.Teleport(new Vector3(left - 1f, leftTop + .06f, PlaneZ));
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
            int respawns = session.checkpoints.RespawnCount; bool usedBook = false;
            float target = right + .7f;
            for (int i = 0; i < 1000 && session.side.transform.position.x < target - .04f; i++)
            {
                session.projection.TickGravity(Step); session.side.Tick(1, false, Step);
                usedBook |= session.side.SupportCollider == motion.Platform.solid;
            }
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.GreaterOrEqual(session.side.transform.position.x, target - .12f,
                "The embedded book must connect the two authored-height landing faces without an invisible collision wall.");
            Assert.IsTrue(usedBook); Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.IsTrue(session.side.Grounded); Assert.AreEqual(rightTop, session.side.transform.position.y, .12f);
            Assert.IsTrue(motion.IsSettled); Assert.IsFalse(motion.IsExpired);
        }
    }
}
