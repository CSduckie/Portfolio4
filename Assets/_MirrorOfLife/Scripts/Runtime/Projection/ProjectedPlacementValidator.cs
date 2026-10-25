using System.Collections.Generic;
using UnityEngine;

namespace MirrorOfLife
{
    // Grid and free placement must validate the same extruded hull before publishing it.
    // One session-owned cache avoids recooking unchanged geometry on every preview frame.
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class ProjectedPlacementValidator : MonoBehaviour
    {
        private const float ContactTolerance = .003f;
        private GameObject queryObject;
        private MeshCollider queryCollider;
        private Mesh queryMesh;
        private Vector2[] queryHull;
        private float queryZ, queryDepth;

        public static bool CanPlace(GameSession session, LabInteractable source, IList<Vector2> hull, out string reason)
        { return Validate(session, source, hull, true, out reason); }

        // Entry already validates the actual capsule against a settled gravity hull.
        internal static bool CanEnter(GameSession session, LabInteractable source, IList<Vector2> hull, out string reason)
        { return Validate(session, source, hull, false, out reason); }

        internal static bool AllowsBookTerrainOverlap(GameSession session, LabInteractable source, Collider collider)
        {
            var book = source != null ? source.GetComponent<BookProjectionSource>() : null;
            if (book == null || !book.isActiveAndEnabled || session == null || session.side == null ||
                collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy ||
                collider is CharacterController || collider.attachedRigidbody != null ||
                (session.side.groundMask.value & (1 << collider.gameObject.layer)) == 0) return false;
            // Only plain static level geometry qualifies. Any scripted ancestor makes
            // this a mechanism: doors, glass, pressure plates, NPCs, goals, mouse blocks,
            // suitcases, projections and linked platforms retain their collision checks.
            return collider.GetComponentsInParent<MonoBehaviour>(true).Length == 0 &&
                collider.GetComponentInParent<Animator>() == null && collider.GetComponentInParent<Animation>() == null;
        }

        private static bool Validate(GameSession session, LabInteractable source, IList<Vector2> hull,
            bool checkPlayer, out string reason)
        {
            reason = "Projection geometry is unavailable.";
            if (session == null || session.side == null || session.tuning == null || session.projection == null || source == null)
                return false;
            if (hull == null || hull.Count < 3) return false;
            var points = new Vector2[hull.Count];
            double twiceArea = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 point = hull[i];
                if (!Finite(point.x) || !Finite(point.y)) { reason = "Projection shape is invalid."; return false; }
                points[i] = point;
            }
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length];
                twiceArea += (double)a.x * b.y - (double)b.x * a.y;
            }
            float z = session.side.transform.position.z, depth = session.tuning.projectionDepth;
            if (System.Math.Abs(twiceArea) < .000002 || !Finite(z) || !Finite(depth) || depth <= 0)
            { reason = "Projection shape is invalid."; return false; }
            if (twiceArea < 0) System.Array.Reverse(points);
            Physics.SyncTransforms();
            // Match PrepareEntry's conservative player clearance: native controller
            // penetration queries can miss its internally moved capsule after teleporting.
            var actor = session.side.GetComponent<CharacterController>();
            if (checkPlayer && actor != null && actor.enabled && MirrorProjection.HullOverlapsBounds(points, actor.bounds))
            { reason = "Projection overlaps Jay."; return false; }
            var carryable = source.GetComponent<CarryableBlock>();
            string blockId = carryable != null ? carryable.blockId : "legacy_source";
            if (session.projection.OverlapsConfirmedProjection(points, blockId))
            { reason = "Projection overlaps another placed block."; return false; }
            var validator = session.GetComponent<ProjectedPlacementValidator>();
            if (validator == null)
            {
                validator = session.gameObject.AddComponent<ProjectedPlacementValidator>();
                validator.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
            }
            var ownPlatform = carryable != null ? session.projection.GetPlatform(carryable.blockId, session.State.Age) : null;
            return validator.ClearProjectedSpace(session, source, ownPlatform, checkPlayer ? null : actor,
                points, z, depth, out reason);
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        private bool ClearProjectedSpace(GameSession session, LabInteractable source, ProjectedPlatform ownPlatform,
            Collider checkedPlayer, Vector2[] hull, float z, float depth, out string reason)
        {
            reason = "Projection collision shape is unavailable.";
            if (queryObject == null)
            {
                queryObject = new GameObject("ProjectedPlacementQuery_Runtime");
                queryObject.hideFlags = HideFlags.HideAndDontSave; queryObject.layer = 2;
                queryCollider = queryObject.AddComponent<MeshCollider>();
                queryCollider.enabled = false; queryCollider.convex = true;
            }
            try
            {
                bool changed = queryMesh == null || queryHull == null || queryHull.Length != hull.Length ||
                    !Mathf.Approximately(queryZ, z) || !Mathf.Approximately(queryDepth, depth);
                if (!changed)
                    for (int i = 0; i < hull.Length; i++)
                        if ((queryHull[i] - hull[i]).sqrMagnitude > .00000001f) { changed = true; break; }
                if (changed) BuildQueryMesh(hull, z, depth);
                queryCollider.enabled = true; Physics.SyncTransforms();
                Bounds bounds = queryCollider.bounds;
                if (bounds.extents.sqrMagnitude < .000001f) return false;
                foreach (var other in Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * .005f,
                    Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (other == null || other == queryCollider || other == checkedPlayer ||
                        other.transform.IsChildOf(source.transform) ||
                        (ownPlatform != null && other == ownPlatform.solid)) continue;
                    // Checkpoints mark progress; their decorative solids reserve no placement space.
                    if (other.GetComponentInParent<CheckpointPoint>() != null) continue;
                    var marker = other.GetComponentInParent<ProgressMarker>();
                    if (marker != null && marker.kind == MarkerKind.Checkpoint) continue;
                    if (AllowsBookTerrainOverlap(session, source, other)) continue;
                    Vector3 direction; float distance;
                    if (Physics.ComputePenetration(queryCollider, queryObject.transform.position, queryObject.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out direction, out distance) && distance > ContactTolerance)
                    { reason = "Projection overlaps " + other.name + "."; return false; }
                }
                reason = null; return true;
            }
            finally
            {
                if (queryCollider != null) queryCollider.enabled = false;
                Physics.SyncTransforms();
            }
        }

        private void BuildQueryMesh(Vector2[] hull, float z, float depth)
        {
            queryCollider.enabled = false; queryCollider.sharedMesh = null;
            Vector2 min = hull[0], max = hull[0];
            foreach (var point in hull) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
            Vector2 center = min * .5f + max * .5f;
            queryObject.transform.SetPositionAndRotation(new Vector3(center.x, center.y, z), Quaternion.identity);
            int n = hull.Length; float half = depth * .5f;
            var vertices = new Vector3[n * 2]; var triangles = new int[(n - 2) * 6 + n * 6];
            for (int i = 0; i < n; i++)
            {
                Vector2 local = hull[i] - center;
                vertices[i] = new Vector3(local.x, local.y, -half); vertices[i + n] = new Vector3(local.x, local.y, half);
            }
            int at = 0;
            for (int i = 1; i < n - 1; i++)
            {
                triangles[at++] = 0; triangles[at++] = i + 1; triangles[at++] = i;
                triangles[at++] = n; triangles[at++] = n + i; triangles[at++] = n + i + 1;
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                triangles[at++] = i; triangles[at++] = j; triangles[at++] = j + n;
                triangles[at++] = i; triangles[at++] = j + n; triangles[at++] = i + n;
            }
            // Replacing a cooked mesh avoids stale PhysX convex data after shape changes.
            var previous = queryMesh;
            queryMesh = new Mesh { name = "ProjectedPlacementQueryMesh_Runtime" };
            queryMesh.vertices = vertices; queryMesh.triangles = triangles; queryMesh.RecalculateBounds();
            queryCollider.sharedMesh = queryMesh;
            queryHull = (Vector2[])hull.Clone(); queryZ = z; queryDepth = depth;
            if (previous != null) Destroy(previous);
        }

        private void OnDisable() { if (queryCollider != null) queryCollider.enabled = false; }
        private void OnDestroy()
        {
            if (queryCollider != null) { queryCollider.enabled = false; queryCollider.sharedMesh = null; }
            if (queryObject != null) Destroy(queryObject);
            if (queryMesh != null) Destroy(queryMesh);
        }
    }
}
