// DRAFT: root may install through Unity MCP. Read-only except temporary preview-scene objects.
// Does not import, save, patch prefabs, touch scene transforms, or call RebuildAndAttach.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Furniture = MirrorOfLife.Editor.AdultRoomFurnitureIntegration;

namespace MirrorOfLife.Editor
{
    public static class AdultCornerFurnitureProbe
    {
        const string Source = "ArtSource/SharedRoom/Adult/UnityExport/Furniture_Animations.json";
        const string ExpectedManifest = "bde80d096f5f244c7be0160e340859636a14d37fcf4bf199b06c4591403902a5";
        const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/";
        const string Models = "Assets/_MirrorOfLife/Art/AdultRoom/Models/";
        const string Clips = "Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture/Animations/";
        const string Baseline = "Documentation/Verification/AdultCorner_20261023/UnityPreparation/GeneratedAssets_BeforePositionPatch.json";
        const string BaselineHash = "50ba69d7d124ac19015e5644341f4bb9196ab10c3383e4054ad579fb06bde2d2";
        [Serializable] sealed class BeforeFile { public string path, sha256, metaSha256; }
        [Serializable] sealed class BeforeFiles { public BeforeFile[] files; }
        static readonly string[] Ids = { "Adult_Archive_Door_Left", "Adult_Archive_Door_Right", "Adult_WorkDesk_Drawer_Lower", "Adult_WorkDesk_Drawer_Upper" };
        static readonly string[] Hashes = {
            "0cbc08374a2c02f6579e0b56c4db882c714e38a2ba6014d839ce59d09676873d",
            "6539499df5f85f7ccd53ed9a92df9c01ab6bc908cf989d51c85c2e96eec5458a",
            "8edbc3fbf0241303b914490e63bf30f02894e92a6d43b43836ec209d4f709e09",
            "eec96c1addafe3ca5baa51e5b927aae919e2294fb8e65782ef46fe16b18cb2b6" };

        // Call after root imports the frozen rev4 FBX files using the existing .meta/importer settings.
        // false validates prospective final positions on temporary copies before making any position change.
        // true additionally requires scene + assembly + individual-part wrapper poses already match rev4.
        public static string Validate(Transform adultRoomRoot, bool requireFinalWrapperPose = false)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
            Require(adultRoomRoot != null && adultRoomRoot.gameObject.scene.path == "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity", "Expected formal Level03.");
            Require(Hash(Source) == ExpectedManifest, "Frozen rev4 source manifest changed.");
            Require(Hash(Baseline) == BaselineHash, "Reviewed revision3 animation baseline changed.");
            var before = JsonUtility.FromJson<BeforeFiles>(File.ReadAllText(Baseline));
            int protectedAnimationAssets = 0;
            foreach (var id in Ids)
            foreach (var protectedPath in new[] { Clips + id + "_Open.anim", Clips + id + "_Close.anim", Clips + id + "_ClosedPose.anim", Clips + id + "_OpenPose.anim",
                "Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture/Controllers/" + id + ".controller" })
            {
                var record = before.files.SingleOrDefault(f => f.path == protectedPath);
                Require(record != null && Hash(protectedPath) == record.sha256 && Hash(protectedPath + ".meta") == record.metaSha256,
                    "Protected revision3 animation/controller or meta changed: " + protectedPath);
                protectedAnimationAssets++;
            }
            var manifest = JsonUtility.FromJson<Furniture.Manifest>(File.ReadAllText(Source));
            Require(manifest.parts.Length == 4 && manifest.parts.Select(p => p.id).OrderBy(x => x).SequenceEqual(Ids.OrderBy(x => x)), "Unexpected furniture set.");
            var sceneContainer = adultRoomRoot.Find("AnimatedFurniture");
            Require(sceneContainer != null, "Missing existing furniture scene container.");
            var assembly = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PF_Adult_AnimatedFurniture.prefab");
            Require(assembly != null, "Missing existing assembly prefab.");
            var preview = EditorSceneManager.NewPreviewScene();
            int references = 0, colliderReferences = 0, finiteSamples = 0, drawerEqualitySamples = 0, doorDiagnosticSamples = 0, endpoints = 0, exactCurveSets = 0, exactKeys = 0;
            double maxDoorSamplingAngle = 0;
            try
            {
                for (int i = 0; i < Ids.Length; i++)
                {
                    var part = manifest.parts.Single(p => p.id == Ids[i]);
                    string path = Models + part.id + ".fbx";
                    Require(Hash(path) == Hashes[i], "Imported file is not frozen rev4: " + path);
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    Require(model != null && model.transform.Find("AssetRoot/Motion") != null, "Missing imported hierarchy: " + part.id);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PF_" + part.id + ".prefab");
                    Require(prefab != null, "Missing existing part prefab: " + part.id);
                    string group = part.kind == "rotation" ? "Adult_ArchivePair/" : "Adult_WorkDeskDrawers/";
                    var existing = new[] { prefab.transform, assembly.transform.Find(group + part.id), sceneContainer.Find(group + part.id) };
                    foreach (var wrapper in existing)
                    {
                        Require(wrapper != null, "Missing existing wrapper: " + part.id);
                        Require(wrapper.GetComponentsInChildren<MeshFilter>(true).Length == part.objects.Length, "Unexpected mesh count.");
                        Require(wrapper.GetComponentsInChildren<MeshCollider>(true).Length == part.objects.Count(p => p.collider == "mesh"), "Unexpected collider count.");
                        foreach (var obj in part.objects)
                        {
                            var oldNode = wrapper.Find(obj.exportPath); var newNode = model.transform.Find(obj.exportPath);
                            Require(oldNode != null && newNode != null, "Missing exact export path: " + obj.exportPath);
                            var oldMesh = oldNode.GetComponent<MeshFilter>(); var newMesh = newNode.GetComponent<MeshFilter>();
                            Require(oldMesh != null && newMesh != null && oldMesh.sharedMesh != null && oldMesh.sharedMesh == newMesh.sharedMesh,
                                "Reimport changed/unresolved mesh reference; stop position-only patch: " + obj.exportPath);
                            references++;
                            if (obj.collider == "mesh")
                            {
                                var collider = oldNode.GetComponent<MeshCollider>();
                                Require(collider != null && collider.sharedMesh == newMesh.sharedMesh, "Reimport changed collider mesh: " + obj.exportPath);
                                colliderReferences++;
                            }
                        }
                        if (requireFinalWrapperPose)
                        {
                            Require(Vector3.Distance(wrapper.position, part.closedTransformUnity.positionUnity) < .001f &&
                                NormalizedRotationDifference(wrapper.rotation, part.closedTransformUnity.rotationUnity) < .01 &&
                                Vector3.Distance(wrapper.lossyScale, part.closedTransformUnity.scaleUnity) < .00001f, "Wrapper still has old/non-unit pose: " + part.id);
                        }
                        var clone = Object.Instantiate(wrapper.gameObject); SceneManager.MoveGameObjectToScene(clone, preview);
                        try
                        {
                            foreach (var animator in clone.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                            clone.transform.SetPositionAndRotation(part.closedTransformUnity.positionUnity, part.closedTransformUnity.rotationUnity);
                            // Preserve every AssetRoot/Motion/mesh scale and local transform; never normalize imported axes.
                            var root = clone.transform.Find("AssetRoot");
                            var open = AssetDatabase.LoadAssetAtPath<AnimationClip>(Clips + part.id + "_Open.anim");
                            var close = AssetDatabase.LoadAssetAtPath<AnimationClip>(Clips + part.id + "_Close.anim");
                            Require(open != null && close != null, "Missing retained clips.");
                            Furniture.ValidateEndpoints(clone, root, part, open, close); endpoints += 4;
                            if (wrapper != prefab.transform) continue;
                            var source = Object.Instantiate(model); SceneManager.MoveGameObjectToScene(source, preview);
                            try
                            {
                                foreach (var animator in source.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                                var sourceMotion = source.transform.Find("AssetRoot/Motion"); var retainedMotion = root.Find("Motion");
                                var takes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                                var expectedTakes = new[] { part.openTake, part.closeTake }; var retained = new[] { open, close };
                                for (int take = 0; take < 2; take++)
                                {
                                    var matches = takes.Where(c => c.name == expectedTakes[take] || c.name.EndsWith("|" + expectedTakes[take], StringComparison.Ordinal)).ToArray();
                                    Require(matches.Length == 1 && Mathf.Abs(matches[0].length - .625f) < .002f && Mathf.Abs(matches[0].frameRate - 24) < .01f, "Wrong imported take/timebase.");
                                    AnimationClip extracted = null;
                                    try
                                    {
                                        var extract = typeof(Furniture).GetMethod("Extract", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                                        Require(extract != null, "Existing production Extract method unavailable.");
                                        extracted = (AnimationClip)extract.Invoke(null, new object[] { matches[0], part, take == 0 ? "Open" : "Close" });
                                        exactKeys += RequireExactExtractedCurves(extracted, retained[take]); exactCurveSets++;
                                        for (int frame = 0; frame <= 15; frame++)
                                        {
                                            float t = frame / 24f;
                                            extracted.SampleAnimation(sourceMotion.parent.gameObject, t); retained[take].SampleAnimation(root.gameObject, t);
                                            RequireFinitePose(sourceMotion); RequireFinitePose(retainedMotion); finiteSamples++;
                                            double angle = NormalizedRotationDifference(sourceMotion.localRotation, retainedMotion.localRotation);
                                            if (part.kind == "translation")
                                            {
                                                Require(Vector3.Distance(sourceMotion.localPosition, retainedMotion.localPosition) < .0001f && angle < .01 &&
                                                    Vector3.Distance(sourceMotion.localScale, retainedMotion.localScale) < .0001f,
                                                    "Drawer extraction sampling differs: " + part.id + " frame " + frame);
                                                drawerEqualitySamples++;
                                            }
                                            else
                                            {
                                                // Persistent and transient quaternion clip samplers differ despite exact same EditorCurve keys.
                                                // This is reported, never mislabelled as per-frame equivalence or hidden by a relaxed tolerance.
                                                maxDoorSamplingAngle = Math.Max(maxDoorSamplingAngle, angle); doorDiagnosticSamples++;
                                            }
                                        }
                                    }
                                    finally { if (extracted != null) Object.DestroyImmediate(extracted); }
                                }
                            }
                            finally { Object.DestroyImmediate(source); }
                        }
                        finally { Object.DestroyImmediate(clone); }
                    }
                }
                return "PASS revision4 placement compatibility: meshRefs=" + references + ", colliderMeshRefs=" + colliderReferences +
                    ", protectedRevision3AnimationAndControllerAssets=" + protectedAnimationAssets + ", exactProductionExtractedCurveSets=" + exactCurveSets +
                    ", exactKeyRecords=" + exactKeys + ", finitePoseSamples=" + finiteSamples + ", drawerSameToleranceSamples=" + drawerEqualitySamples +
                    ", worldEndpointSamples=" + endpoints + ", requireFinalWrapperPose=" + requireFinalWrapperPose +
                    ". DIAGNOSTIC ONLY: doorTransientVsPersistentSamples=" + doorDiagnosticSamples + ", maxNormalizedDoorSamplingDifferenceDegrees=" +
                    maxDoorSamplingAngle.ToString("R", System.Globalization.CultureInfo.InvariantCulture) +
                    "; door intermediate sampler equivalence is NOT claimed. All existing production animation bytes are preserved. No assets or live transforms modified.";
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        static int RequireExactExtractedCurves(AnimationClip fresh, AnimationClip retained)
        {
            Require(fresh != null && retained != null && fresh.length == retained.length && fresh.frameRate == retained.frameRate &&
                fresh.legacy == retained.legacy && fresh.wrapMode == retained.wrapMode, "Extracted clip metadata differs.");
            var freshBindings = AnimationUtility.GetCurveBindings(fresh); var retainedBindings = AnimationUtility.GetCurveBindings(retained);
            Require(freshBindings.Length == retainedBindings.Length, "Extracted binding count differs."); int count = 0;
            foreach (var binding in freshBindings)
            {
                var matches = retainedBindings.Where(b => b.path == binding.path && b.type == binding.type && b.propertyName == binding.propertyName).ToArray();
                Require(matches.Length == 1, "Extracted binding differs: " + binding.path + " / " + binding.propertyName);
                var a = AnimationUtility.GetEditorCurve(fresh, binding); var bcurve = AnimationUtility.GetEditorCurve(retained, matches[0]);
                var ak = a.keys; var bk = bcurve.keys; Require(ak.Length == bk.Length, "Extracted key count differs.");
                for (int i = 0; i < ak.Length; i++)
                {
                    var x = ak[i]; var y = bk[i];
                    Require(x.time == y.time && x.value == y.value && x.inTangent == y.inTangent && x.outTangent == y.outTangent &&
                        x.inWeight == y.inWeight && x.outWeight == y.outWeight && x.weightedMode == y.weightedMode &&
                        AnimationUtility.GetKeyLeftTangentMode(a, i) == AnimationUtility.GetKeyLeftTangentMode(bcurve, i) &&
                        AnimationUtility.GetKeyRightTangentMode(a, i) == AnimationUtility.GetKeyRightTangentMode(bcurve, i),
                        "Extracted key/tangent/weight differs: " + fresh.name + " / " + binding.propertyName + " key " + i);
                    count++;
                }
            }
            return count;
        }
        static void RequireFinitePose(Transform t)
        {
            var p = t.localPosition; var q = t.localRotation; var s = t.localScale;
            Require(new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w, s.x, s.y, s.z }.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), "Nonfinite sampled pose.");
        }
        static double NormalizedRotationDifference(Quaternion a, Quaternion b)
        {
            double ax = a.x, ay = a.y, az = a.z, aw = a.w, bx = b.x, by = b.y, bz = b.z, bw = b.w;
            double an = Math.Sqrt(ax * ax + ay * ay + az * az + aw * aw), bn = Math.Sqrt(bx * bx + by * by + bz * bz + bw * bw);
            Require(an > 1e-12 && bn > 1e-12, "Zero quaternion."); double sign = ax * bx + ay * by + az * bz + aw * bw < 0 ? -1 : 1;
            double dx = ax / an - sign * bx / bn, dy = ay / an - sign * by / bn, dz = az / an - sign * bz / bn, dw = aw / an - sign * bw / bn;
            double sx = ax / an + sign * bx / bn, sy = ay / an + sign * by / bn, sz = az / an + sign * bz / bn, sw = aw / an + sign * bw / bn;
            return 4 * Math.Atan2(Math.Sqrt(dx * dx + dy * dy + dz * dz + dw * dw), Math.Sqrt(sx * sx + sy * sy + sz * sz + sw * sw)) * 180 / Math.PI;
        }
        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        static string Hash(string path)
        { using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    }
}
