using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Tests
{
    // Test helper only. Motion comes from actual Unity-imported take samples, not the exporter coordinate helper.
    // No model movement, invented animation frame, scene mutation or independent capture camera.
    internal sealed class AdultCaseLongEdgeEvidence
    {
        const string Output = "Documentation/Verification/AdultCaseConnected_20261027";
        const string ShapeManifestPath = "ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027/UnityExport/Suitcase_Packing.json";
        const string MotionContractPath = Output + "/ImportedMotionContract.json";
        const string ImportedBasisPath = Output + "/ImportedBasis.json";
        [Serializable] public sealed class Pose { public Vector3 positionUnity, scaleUnity; public Quaternion rotationUnity; }
        [Serializable] public sealed class Shape { public Vector3 minimumUnity, maximumUnity; }
        [Serializable] public sealed class Part { public string sourceName, exportPath; public Pose localTransformUnity; }
        [Serializable] public sealed class Lid { public string exportPath; public Pose closedLocalTransformUnity, openedLocalTransformUnity; }
        [Serializable] public sealed class Flat { public Pose flatLocalTransformUnity; }
        [Serializable] public sealed class Manifest
        { public string patch; public Lid lidAnimation; public Flat packingPose; public Part[] objects; public Shape standingClosedBoundsPickupLocalUnity; }
        [Serializable] public sealed class MotionContract
        {
            public string sourceSHA256, modelPath, derivedFrom;
            public float[] closedQuaternion, openQuaternion, lidDeltaEuler, lidPosition, flatQuaternion, floorEuler, targetPosition, hingeAxisLocal, targetBasisCorrectionEuler;
            public float documentScale;
        }
        [Serializable] public sealed class ImportedNode { public string path; public float[] position, rotation, scale; }
        [Serializable] public sealed class ImportedNodes { public ImportedNode[] rows; }
        [Serializable] public sealed class Frame
        {
            public string label, phase, mode, screenshot, captureWarning;
            public int frame, meshVertices, targetSamples, targetOnscreen, targetSelfVisible;
            public float time, minimumVertexY, floorPlaneDistance, hingeAxisLongEdgeErrorDegrees, lidAngleDegrees,
                targetVisibleRate, targetOnscreenRate;
            public Vector3 hingeAxisWorld, measuredLongAxisWorld, targetWorld, targetViewport, cameraPosition;
            public Quaternion lidLocalRotation, cameraRotation;
            public bool collected, targetMeshVisibilityMeasured, imageExists;
            public Vector3 inventoryMeshSize;
            public Quaternion inventoryLidLocalRotation;
            public bool documentFlatMeasured;
            public float documentNormalUpDot;
            public Vector3 documentNormalWorld, documentLongAxisInPlacementFrame, documentSourceSize, documentPackedSizeInPlacementFrame, expectedDocumentPackedSize;
        }
        [Serializable] sealed class Report
        {
            public string shapeManifest, shapeManifestSha256, motionContract, motionContractSha256, importedBasisSha256, sourceFBXPath, sourceFBXSha256, outputFolder;
            public string visibilityScope = "Diagnostic only: target and planned document footprint against caseVisual triangles; scene occlusion judged from screenshots.";
            public string screenshotTiming = "ScreenCapture requests use the recorded real phase. Two ordinary frames follow; no WaitForEndOfFrame, pause or synthetic pose.";
            public Vector3 closedBodySize, hingePointInPickupLocal;
            public List<Frame> captures = new List<Frame>();
            public List<Frame> motionSamples = new List<Frame>();
        }
        sealed class Geometry { public MeshFilter filter; public Vector3[] vertices; public int[] triangles; }
        readonly GameSession session;
        readonly AdultSuitcasePickup pickup;
        readonly Transform body;
        readonly Geometry[] geometry;
        readonly Vector3[] documentVerticesInVisual;
        readonly Vector3 documentSourceSize;
        readonly Matrix4x4 bodyAtRest, targetAtRest;
        readonly Quaternion closedRotation, openedRotation, delta;
        readonly string lidExportPath;
        readonly Vector3 longAxisLocal;
        readonly Report report = new Report();
        readonly string folder, reportFile;
        int lastSampleFrame = -1;

        public AdultCaseLongEdgeEvidence(GameSession value)
        {
            session = value; pickup = session.adultSuitcase.roomPickup;
            string project = Directory.GetParent(Application.dataPath).FullName;
            string shapePath = Path.Combine(project, ShapeManifestPath), motionPath = Path.Combine(project, MotionContractPath), basisPath = Path.Combine(project, ImportedBasisPath);
            Assert.IsTrue(File.Exists(shapePath) && File.Exists(motionPath) && File.Exists(basisPath), "Frozen export and actual imported-motion evidence are required.");
            Manifest contract = JsonUtility.FromJson<Manifest>(File.ReadAllText(shapePath));
            MotionContract motion = JsonUtility.FromJson<MotionContract>(File.ReadAllText(motionPath));
            ImportedNodes basis = JsonUtility.FromJson<ImportedNodes>("{\"rows\":" + File.ReadAllText(basisPath) + "}");
            Assert.IsNotNull(contract); Assert.IsNotNull(contract.lidAnimation); Assert.IsNotNull(contract.objects); Assert.IsNotNull(motion); Assert.IsNotNull(basis.rows);
            string modelFile = Path.Combine(project, motion.modelPath);
            Assert.IsTrue(File.Exists(modelFile)); Assert.AreEqual(motion.sourceSHA256.ToUpperInvariant(), Hash(modelFile), "Imported FBX must match the frozen motion sample source.");
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            Part bodySpec = contract.objects.Single(p => p.sourceName == "Suitcase_Body");
            body = ExactSuffix(pickup.caseVisual, bodySpec.exportPath);
            Assert.AreSame(ExactSuffix(pickup.caseVisual, contract.lidAnimation.exportPath), pickup.lidPivot);
            string targetPath = contract.objects.Single(p => p.sourceName == "ContentsTarget").exportPath;
            Assert.AreSame(ExactSuffix(pickup.caseVisual, targetPath), pickup.packingTarget);
            ImportedNode importedLid = basis.rows.Single(n => (n.path == contract.lidAnimation.exportPath || n.path.EndsWith("/" + contract.lidAnimation.exportPath, StringComparison.Ordinal)));
            ImportedNode importedTarget = basis.rows.Single(n => (n.path == targetPath || n.path.EndsWith("/" + targetPath, StringComparison.Ordinal)));
            closedRotation = Q(motion.closedQuaternion);
            openedRotation = Q(motion.openQuaternion);
            lidExportPath = contract.lidAnimation.exportPath;
            delta = Quaternion.Inverse(closedRotation) * openedRotation;
            Assert.Less(Quaternion.Angle(pickup.lidPivot.localRotation, closedRotation), .15f, "Closed hinge pose differs from sampled Unity take.");
            Assert.Less(Vector3.Distance(pickup.lidPivot.localPosition, V(motion.lidPosition)), .003f);
            Assert.Less(Vector3.Distance(pickup.lidPivot.localScale, V(importedLid.scale)), .001f);
            Assert.Less(Vector3.Distance(pickup.packingTarget.localPosition, V(motion.targetPosition)), .003f);
            Quaternion expectedTarget = Q(importedTarget.rotation) * Quaternion.Euler(V(motion.targetBasisCorrectionEuler));
            Assert.Less(Quaternion.Angle(pickup.packingTarget.localRotation, expectedTarget), .15f);
            Assert.AreEqual(motion.documentScale, pickup.packedDocumentScale, .0001f);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(pickup.lidOpenEuler), delta), .15f, "Runtime hinge delta is not inverse(closed)*opened.");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(pickup.floorEulerOffset), Q(motion.flatQuaternion)), .15f);
            Assert.IsFalse(body.IsChildOf(pickup.lidPivot)); Assert.IsFalse(pickup.packingTarget.IsChildOf(pickup.lidPivot));
            geometry = pickup.caseVisual.GetComponentsInChildren<MeshFilter>(true).Select(f => {
                Assert.IsNotNull(f.sharedMesh); Assert.IsTrue(f.sharedMesh.isReadable);
                return new Geometry { filter = f, vertices = f.sharedMesh.vertices, triangles = f.sharedMesh.triangles };
            }).ToArray();
            var documentGeometry = pickup.documentsVisual.GetComponentsInChildren<MeshFilter>(true).Select(f => {
                Assert.IsNotNull(f.sharedMesh); Assert.IsTrue(f.sharedMesh.isReadable);
                return new Geometry { filter = f, vertices = f.sharedMesh.vertices };
            }).ToArray();
            documentSourceSize = BoundsIn(pickup.documentsVisual, documentGeometry).size;
            Assert.Less(Vector3.Distance(documentSourceSize, new Vector3(.65f, .08f, .48f)), .003f, "The measured source document dimensions changed.");
            documentVerticesInVisual = documentGeometry.SelectMany(g => g.vertices.Select(v =>
                pickup.documentsVisual.InverseTransformPoint(g.filter.transform.TransformPoint(v)))).ToArray();
            Bounds closed = BoundsIn(pickup.transform, geometry);
            Assert.Less(Vector3.Distance(closed.min, contract.standingClosedBoundsPickupLocalUnity.minimumUnity), .004f);
            Assert.Less(Vector3.Distance(closed.max, contract.standingClosedBoundsPickupLocalUnity.maximumUnity), .004f);
            Bounds bodyBounds = BoundsIn(pickup.transform, geometry.Where(g => g.filter.transform == body).ToArray());
            // Independent geometric cross-check: measure the closed body, do not copy a claimed raw axis.
            int longest = bodyBounds.size.x > bodyBounds.size.y ? 0 : 1;
            if (bodyBounds.size.z > bodyBounds.size[longest]) longest = 2;
            int second = Enumerable.Range(0, 3).Where(i => i != longest).OrderByDescending(i => bodyBounds.size[i]).First();
            Assert.Greater(bodyBounds.size[longest], bodyBounds.size[second] * 1.4f, "Body does not have a distinct measured long direction.");
            longAxisLocal = longest == 0 ? Vector3.right : longest == 1 ? Vector3.up : Vector3.forward;
            Vector3 pivotLocal = pickup.transform.InverseTransformPoint(pickup.lidPivot.position);
            Assert.That(pivotLocal[longest], Is.InRange(bodyBounds.min[longest] - .01f, bodyBounds.max[longest] + .01f), "Hinge is outside the long-edge span.");
            float sideDistance = Mathf.Min(Mathf.Abs(pivotLocal[second] - bodyBounds.min[second]), Mathf.Abs(pivotLocal[second] - bodyBounds.max[second]));
            Assert.Less(sideDistance, .04f, "Hinge runs through the body centre instead of a long side (4 cm includes the authored hinge clearance).");
            bodyAtRest = pickup.transform.worldToLocalMatrix * body.localToWorldMatrix;
            targetAtRest = pickup.transform.worldToLocalMatrix * pickup.packingTarget.localToWorldMatrix;
            string run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            folder = Path.Combine(project, Output, "Screenshots", run); Directory.CreateDirectory(folder);
            reportFile = Path.Combine(folder, "LongEdgeEvidence.json");
            report.shapeManifest = ShapeManifestPath; report.shapeManifestSha256 = Hash(shapePath);
            report.motionContract = MotionContractPath; report.motionContractSha256 = Hash(motionPath); report.importedBasisSha256 = Hash(basisPath);
            report.sourceFBXPath = motion.modelPath; report.sourceFBXSha256 = Hash(modelFile); report.outputFolder = folder;
            report.closedBodySize = bodyBounds.size; report.hingePointInPickupLocal = pivotLocal;
            Sample(); Save();
        }
        public void Sample()
        {
            if (lastSampleFrame == Time.frameCount) return; lastSampleFrame = Time.frameCount;
            Frame row = Measure(session.roomCamera, false); report.motionSamples.Add(row);
            Assert.Less(row.hingeAxisLongEdgeErrorDegrees, 2f, "Actual Unity hinge axis must follow the measured long body direction.");
            AssertMatrix(bodyAtRest, pickup.transform.worldToLocalMatrix * body.localToWorldMatrix, "Body moved relative to the pickup.");
            AssertMatrix(targetAtRest, pickup.transform.worldToLocalMatrix * pickup.packingTarget.localToWorldMatrix, "Packing target moved with the lid.");
            if (pickup.Phase == AdultSuitcasePickup.PackingPhase.Open)
                Assert.Less(Quaternion.Angle(pickup.lidPivot.localRotation, openedRotation), .20f, "Open pose differs from frozen Unity contract.");
            if (pickup.Phase == AdultSuitcasePickup.PackingPhase.Opening || pickup.Phase == AdultSuitcasePickup.PackingPhase.Open ||
                pickup.Phase == AdultSuitcasePickup.PackingPhase.Packing || pickup.Phase == AdultSuitcasePickup.PackingPhase.Closing)
            {
                Assert.GreaterOrEqual(row.floorPlaneDistance, -.003f, "A real body/lid vertex passed through the original room floor.");
                Assert.Greater(row.documentNormalUpDot, .99f, "The planned document face must point up when the case is placed on the floor.");
                Assert.Greater(Vector3.Dot(row.documentLongAxisInPlacementFrame, Vector3.forward), .99f, "The document long direction must follow the flat case length.");
                for (int axis = 0; axis < 3; axis++) Assert.Less(Mathf.Abs(row.documentPackedSizeInPlacementFrame[axis] - row.expectedDocumentPackedSize[axis]), .003f,
                    "Packed document bounds differ on placement-frame axis " + axis + ".");
            }
        }
        public IEnumerator Capture(string label, Camera actualCamera)
        {
            yield return null; Sample();
            Frame row = Measure(actualCamera, true); row.label = label; row.screenshot = Path.Combine(folder, label + ".png");
            if (label == "2D") {
                var bag = pickup.owner.inventorySuitcase;
                var visual = bag.transform.Find("AdultPackingVisual"); Assert.IsNotNull(visual); Assert.IsTrue(bag.gameObject.activeInHierarchy);
                row.inventoryLidLocalRotation = ExactSuffix(visual, lidExportPath).localRotation;
                Assert.Less(Quaternion.Angle(row.inventoryLidLocalRotation, closedRotation), .15f, "2D inventory case must remain closed.");
                Bounds fitted = BoundsIn(bag.transform, visual.GetComponentsInChildren<MeshFilter>(true).Select(f => new Geometry { filter = f, vertices = f.sharedMesh.vertices }).ToArray());
                row.inventoryMeshSize = fitted.size;
                Assert.Less(Vector3.Distance(fitted.size, bag.solid.size), .004f); Assert.Less(Vector3.Distance(fitted.center, bag.solid.center), .004f);
            }
            report.captures.Add(row); Save();
            try { ScreenCapture.CaptureScreenshot(row.screenshot); }
            catch (Exception e) { row.captureWarning = e.Message; }
            yield return null; Sample(); yield return null; Sample();
            row.imageExists = File.Exists(row.screenshot); Save();
        }
        public void Finish()
        {
            foreach (Frame c in report.captures) c.imageExists = File.Exists(c.screenshot);
            Save();
        }
        public void AssertEvidenceRequested()
        {
            CollectionAssert.AreEquivalent(new[] { "Closed", "Open", "DocumentsFlight", "Closing", "2D" }, report.captures.Select(c => c.label).ToArray());
            Assert.AreEqual("WorldClosed", report.captures.Single(c => c.label == "Closed").phase);
            Assert.AreEqual("Open", report.captures.Single(c => c.label == "Open").phase);
            Assert.AreEqual("Packing", report.captures.Single(c => c.label == "DocumentsFlight").phase);
            Assert.AreEqual("Closing", report.captures.Single(c => c.label == "Closing").phase);
            Assert.AreEqual("Side", report.captures.Single(c => c.label == "2D").mode);
            Finish();
        }
        Frame Measure(Camera camera, bool visibility)
        {
            float angle; Vector3 localAxis; Shortest(delta).ToAngleAxis(out angle, out localAxis);
            Vector3 worldAxis = pickup.lidPivot.parent.TransformVector(closedRotation * localAxis).normalized;
            Vector3 worldLong = pickup.transform.TransformVector(longAxisLocal).normalized;
            RaycastHit hit; Vector3 probe = pickup.transform.position; probe.y = pickup.placementFloor.bounds.max.y + 2;
            Assert.IsTrue(pickup.placementFloor.Raycast(new Ray(probe, Vector3.down), out hit, 5f + pickup.placementFloor.bounds.size.y), "The suitcase projection must remain over the original floor.");
            var row = new Frame { phase = pickup.Phase.ToString(), mode = session.State.Mode.ToString(), frame = Time.frameCount, time = Time.time,
                minimumVertexY = float.PositiveInfinity, floorPlaneDistance = float.PositiveInfinity, hingeAxisWorld = worldAxis, measuredLongAxisWorld = worldLong,
                hingeAxisLongEdgeErrorDegrees = Mathf.Acos(Mathf.Clamp(Mathf.Abs(Vector3.Dot(worldAxis, worldLong)), 0, 1)) * Mathf.Rad2Deg,
                lidAngleDegrees = Quaternion.Angle(closedRotation, pickup.lidPivot.localRotation), lidLocalRotation = pickup.lidPivot.localRotation,
                targetWorld = pickup.packingTarget.position, targetViewport = camera.WorldToViewportPoint(pickup.packingTarget.position),
                cameraPosition = camera.transform.position, cameraRotation = camera.transform.rotation, collected = pickup.owner.IsCollected };
            foreach (var g in geometry) foreach (Vector3 p in g.vertices) {
                Vector3 world = g.filter.transform.TransformPoint(p); row.meshVertices++;
                row.minimumVertexY = Mathf.Min(row.minimumVertexY, world.y); row.floorPlaneDistance = Mathf.Min(row.floorPlaneDistance, Vector3.Dot(world - hit.point, hit.normal));
            }
            if (pickup.Phase == AdultSuitcasePickup.PackingPhase.Opening || pickup.Phase == AdultSuitcasePickup.PackingPhase.Open ||
                pickup.Phase == AdultSuitcasePickup.PackingPhase.Packing || pickup.Phase == AdultSuitcasePickup.PackingPhase.Closing)
                MeasureFlatDocuments(row);
            if (visibility && session.State.Mode == WorldMode.Room) RecordVisibility(camera, row);
            return row;
        }
        void MeasureFlatDocuments(Frame row)
        {
            // Remove only the player's placement yaw. The actual flat pose and corrected target
            // basis still determine every measured document vertex; no model transform is edited.
            Quaternion heading = pickup.transform.rotation * Quaternion.Inverse(Quaternion.Euler(pickup.floorEulerOffset));
            Quaternion toPlacement = Quaternion.Inverse(heading);
            Quaternion rotation = toPlacement * pickup.packingTarget.rotation;
            Vector3 s = pickup.documentsVisual.lossyScale;
            Vector3 scale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) * pickup.packedDocumentScale;
            bool first = true; Bounds bounds = new Bounds();
            foreach (Vector3 vertex in documentVerticesInVisual) {
                Vector3 p = rotation * Vector3.Scale(vertex, scale);
                if (first) { bounds = new Bounds(p, Vector3.zero); first = false; } else bounds.Encapsulate(p);
            }
            row.documentFlatMeasured = true;
            row.documentNormalWorld = pickup.packingTarget.rotation * Vector3.up;
            row.documentNormalUpDot = Vector3.Dot(row.documentNormalWorld, Vector3.up);
            row.documentLongAxisInPlacementFrame = rotation * Vector3.right;
            row.documentSourceSize = documentSourceSize;
            row.documentPackedSizeInPlacementFrame = bounds.size;
            row.expectedDocumentPackedSize = new Vector3(documentSourceSize.z * scale.z, documentSourceSize.y * scale.y, documentSourceSize.x * scale.x);
        }
        void RecordVisibility(Camera camera, Frame row)
        {
            var docGeometry = pickup.documentsVisual.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh && f.sharedMesh.isReadable)
                .Select(f => new Geometry { filter = f, vertices = f.sharedMesh.vertices }).ToArray();
            if (docGeometry.Length == 0) { row.captureWarning = "No readable document geometry for diagnostic target-footprint sampling."; return; }
            Bounds docs = BoundsIn(pickup.documentsVisual, docGeometry);
            var probes = new List<Vector3> { pickup.packingTarget.position };
            foreach (float u in new[] { .15f, .5f, .85f }) foreach (float v in new[] { .15f, .5f, .85f }) {
                Vector3 p = new Vector3(Mathf.Lerp(docs.min.x, docs.max.x, u), docs.max.y + .004f, Mathf.Lerp(docs.min.z, docs.max.z, v));
                p = Vector3.Scale(p, pickup.documentsVisual.lossyScale) * pickup.packedDocumentScale;
                probes.Add(pickup.packingTarget.position + pickup.packingTarget.rotation * p);
            }
            foreach (Vector3 p in probes) {
                row.targetSamples++; Vector3 viewport = camera.WorldToViewportPoint(p);
                bool onscreen = viewport.z > camera.nearClipPlane && viewport.z < camera.farClipPlane && viewport.x >= 0 && viewport.x <= 1 && viewport.y >= 0 && viewport.y <= 1;
                if (!onscreen) continue; row.targetOnscreen++;
                Vector3 direction = p - camera.transform.position; float distance = direction.magnitude; direction /= distance;
                bool blocked = false;
                foreach (var g in geometry) {
                    var r = g.filter.GetComponent<Renderer>(); if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    for (int i = 0; i < g.triangles.Length && !blocked; i += 3) {
                        Vector3 a = g.filter.transform.TransformPoint(g.vertices[g.triangles[i]]), b = g.filter.transform.TransformPoint(g.vertices[g.triangles[i + 1]]), c = g.filter.transform.TransformPoint(g.vertices[g.triangles[i + 2]]);
                        blocked = TriangleBefore(camera.transform.position, direction, distance - .008f, a, b, c);
                    }
                    if (blocked) break;
                }
                if (!blocked) row.targetSelfVisible++;
            }
            row.targetMeshVisibilityMeasured = true; row.targetVisibleRate = (float)row.targetSelfVisible / row.targetSamples; row.targetOnscreenRate = (float)row.targetOnscreen / row.targetSamples;
        }
        static bool TriangleBefore(Vector3 origin, Vector3 direction, float limit, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(direction, e2); float determinant = Vector3.Dot(e1, p);
            if (Mathf.Abs(determinant) < .00000001f) return false;
            float inverse = 1 / determinant; Vector3 t = origin - a; float u = Vector3.Dot(t, p) * inverse; if (u < 0 || u > 1) return false;
            Vector3 q = Vector3.Cross(t, e1); float v = Vector3.Dot(direction, q) * inverse; if (v < 0 || u + v > 1) return false;
            float distance = Vector3.Dot(e2, q) * inverse; return distance > .001f && distance < limit;
        }
        static Bounds BoundsIn(Transform root, Geometry[] meshes)
        {
            bool first = true; Bounds result = new Bounds();
            foreach (var g in meshes) foreach (Vector3 v in g.vertices) {
                Vector3 p = root.InverseTransformPoint(g.filter.transform.TransformPoint(v));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; } else result.Encapsulate(p);
            }
            Assert.IsFalse(first, "No mesh vertices measured."); return result;
        }
        static Transform ExactSuffix(Transform root, string path)
        { Assert.IsFalse(string.IsNullOrEmpty(path)); return root.GetComponentsInChildren<Transform>(true).Single(t => PathOf(t).EndsWith("/" + path, StringComparison.Ordinal)); }
        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
        static Quaternion Shortest(Quaternion q) { return q.w < 0 ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q; }
        static Vector3 V(float[] value) { Assert.IsNotNull(value); Assert.AreEqual(3, value.Length); return new Vector3(value[0], value[1], value[2]); }
        static Quaternion Q(float[] value) { Assert.IsNotNull(value); Assert.AreEqual(4, value.Length); return new Quaternion(value[0], value[1], value[2], value[3]); }
        static void AssertMatrix(Matrix4x4 a, Matrix4x4 b, string reason)
        { for (int i = 0; i < 16; i++) Assert.Less(Mathf.Abs(a[i] - b[i]), .0003f, reason); }
        void Save() { File.WriteAllText(reportFile, JsonUtility.ToJson(report, true)); }
        static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
    }
}
