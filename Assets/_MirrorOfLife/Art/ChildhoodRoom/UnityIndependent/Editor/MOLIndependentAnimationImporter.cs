// Copy this entire UnityIndependent folder into Assets, then use the menu below.
// Requires Unity 6000.2. Does not modify or save any existing scene.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.UnityIndependent.Editor
{
    public static class MOLIndependentAnimationImporter
    {
        const string ManifestName = "Independent_Animations.json";
        const string OpenParameter = "IsOpen";

        [Serializable] public class Manifest
        {
            public int schemaVersion;
            public Group[] groups;
        }
        [Serializable] public class Group
        {
            public string id, model;
            public Part[] components;
            public Attachment[] attachments;
            public Vector3 expectedBoundsCenterUnity, expectedBoundsSizeUnity;
        }
        [Serializable] public class Part
        {
            public string id, model, socket, motion, openTake, closeTake;
        }
        [Serializable] public class Attachment { public string groupId, socket; }
        [Serializable] public class BuildReport
        {
            public bool success;
            public string unityVersion, manifest, generatedAtUtc, error;
            public int prefabCount, componentCount, controllerCount, animationClipCount;
            public List<PartReport> components = new List<PartReport>();
            public List<GroupReport> groups = new List<GroupReport>();
        }
        [Serializable] public class PartReport
        {
            public string id, model, controller, animatorPath;
            public string[] properties;
            public int sourceOpenBindings, sourceCloseBindings, retainedBindings;
            public float openSeconds, closeSeconds, translationMetres, rotationDegrees;
            public Vector3 closedPosition, openPosition, geometrySizeMetres;
            public bool endpointsMatch, independentBindings;
            public TransformReport[] importedAncestors;
            public TransformReport[] mountedAncestors;
            public TransformReport socketTransform;
            public Vector3 worldTravelMetres;
            public bool controllerPlaybackVerified, unrelatedTransformsUnchanged, drawerTravelIsOutward;
        }
        [Serializable] public class GroupReport
        {
            public string id, prefab;
            public int independentAnimators;
            public Vector3 geometrySizeMetres;
            public TransformReport[] importedFrames;
            public Vector3 geometryCenterMetres, expectedCenterMetres, expectedSizeMetres;
            public bool boundsMatchSource;
        }
        [Serializable] public class TransformReport
        {
            public string path;
            public Vector3 position, eulerAngles, scale;
        }
        struct Pose
        {
            public Vector3 position, scale;
            public Quaternion rotation;
            public static Pose Read(Transform t)
            {
                return new Pose { position = t.localPosition, rotation = t.localRotation, scale = t.localScale };
            }
            public void Apply(Transform t)
            {
                t.SetLocalPositionAndRotation(position, rotation);
                t.localScale = scale;
            }
        }
        sealed class PartAssets
        {
            public Part spec;
            public AnimationClip open, close, closedPose, openPose;
            public AnimatorController controller;
            public PartReport report;
        }

        [MenuItem("Tools/Mirror Of Life/Build Independent Room Props")]
        public static void BuildFromMenu()
        {
            var report = Build(FindManifest(null));
            Debug.Log($"Mirror Of Life: built {report.prefabCount} prefabs, " +
                $"{report.controllerCount} independent controllers and {report.animationClipCount} clips. " +
                "See Generated/Build_Report.json inside the package.");
        }

        // -executeMethod MirrorOfLife.UnityIndependent.Editor.MOLIndependentAnimationImporter.BuildFromCommandLine
        // Optional: -molIndependentManifest Assets/UnityIndependent/Independent_Animations.json
        public static void BuildFromCommandLine()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-molIndependentManifest");
                string requested = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
                Build(FindManifest(requested));
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static string FindManifest(string requested)
        {
            if (!string.IsNullOrEmpty(requested))
            {
                requested = requested.Replace('\\', '/');
                Require(requested.StartsWith("Assets/", StringComparison.Ordinal) &&
                    File.Exists(Absolute(requested)), "Manifest must be an existing file under Assets.");
                return requested;
            }
            var candidates = AssetDatabase.FindAssets("Independent_Animations")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileName(p) == ManifestName).ToArray();
            Require(candidates.Length == 1, "Expected exactly one " + ManifestName +
                " under Assets; found " + candidates.Length + ". Use -molIndependentManifest when necessary.");
            return candidates[0];
        }

        public static BuildReport Build(string manifestPath)
        {
            string package = Path.GetDirectoryName(manifestPath).Replace('\\', '/');
            string generated = package + "/Generated";
            var report = new BuildReport {
                unityVersion = Application.unityVersion, manifest = manifestPath,
                generatedAtUtc = DateTime.UtcNow.ToString("o")
            };
            try
            {
                Require(package.StartsWith("Assets/", StringComparison.Ordinal), "Package must be under Assets.");
                var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Absolute(manifestPath)));
                Require(manifest != null && manifest.schemaVersion == 1 && manifest.groups != null,
                    "Unsupported or invalid manifest.");
                Require(manifest.groups.Length > 0, "Manifest has no groups.");
                EnsureFolder(generated + "/Animations");
                EnsureFolder(generated + "/Controllers");
                EnsureFolder(generated + "/Prefabs");
                var ids = new HashSet<string>();
                var partAssets = new Dictionary<string, PartAssets>();
                var groups = new Dictionary<string, Group>();
                foreach (var group in manifest.groups)
                {
                    Require(IsSafeName(group.id) && !groups.ContainsKey(group.id), "Invalid or duplicate group id.");
                    groups.Add(group.id, group);
                    ConfigureModel(Resolve(package, group.model), false);
                    foreach (var part in group.components ?? Array.Empty<Part>())
                    {
                        Require(IsSafeName(part.id) && ids.Add(part.id), "Invalid or duplicate component id: " + part.id);
                        Require(part.motion == "Motion" && !string.IsNullOrEmpty(part.socket),
                            part.id + ": expected a Motion node and a socket.");
                        string model = Resolve(package, part.model);
                        ConfigureModel(model, true, part);
                        var clips = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().ToArray();
                        var sourceOpen = UniqueClip(clips, part.openTake);
                        var sourceClose = UniqueClip(clips, part.closeTake);
                        var assets = new PartAssets { spec = part };
                        assets.open = ExtractClip(sourceOpen, part.id + "_Open", generated);
                        assets.close = ExtractClip(sourceClose, part.id + "_Close", generated);
                        Require(BindingNames(assets.open).SequenceEqual(BindingNames(assets.close)),
                            part.id + ": Open and Close must animate the same properties.");
                        assets.closedPose = MakePose(assets.open, 0, part.id + "_ClosedPose", generated);
                        assets.openPose = MakePose(assets.open, assets.open.length, part.id + "_OpenPose", generated);
                        assets.controller = MakeController(assets, generated);
                        assets.report = new PartReport {
                            id = part.id, model = model,
                            controller = AssetDatabase.GetAssetPath(assets.controller),
                            properties = BindingNames(assets.open),
                            sourceOpenBindings = AnimationUtility.GetCurveBindings(sourceOpen).Length,
                            sourceCloseBindings = AnimationUtility.GetCurveBindings(sourceClose).Length,
                            retainedBindings = AnimationUtility.GetCurveBindings(assets.open).Length,
                            openSeconds = assets.open.length, closeSeconds = assets.close.length,
                            independentBindings = true
                        };
                        partAssets.Add(part.id, assets);
                        report.components.Add(assets.report);
                    }
                }
                var built = new Dictionary<string, GameObject>();
                var visiting = new HashSet<string>();
                foreach (var group in manifest.groups)
                    BuildGroup(group.id, package, generated, groups, partAssets, built, visiting, report);
                report.prefabCount = built.Count;
                report.componentCount = partAssets.Count;
                report.controllerCount = partAssets.Count;
                report.animationClipCount = partAssets.Count * 4;
                report.success = true;
                AssetDatabase.SaveAssets();
                return report;
            }
            catch (Exception e)
            {
                report.error = e.ToString();
                throw;
            }
            finally
            {
                Directory.CreateDirectory(Absolute(generated));
                string reportPath = generated + "/Build_Report.json";
                File.WriteAllText(Absolute(reportPath), JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(reportPath);
            }
        }

        static void ConfigureModel(string path, bool animated, Part part = null)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer != null, "No ModelImporter for " + path);
            importer.importAnimation = animated;
            importer.preserveHierarchy = true;
            importer.optimizeGameObjects = false;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.useFileUnits = true;
            importer.bakeAxisConversion = true;
            if (animated)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.resampleCurves = true;
                importer.motionNodeName = "";
            }
            importer.SaveAndReimport();
            if (!animated) return;
            var defaults = importer.defaultClipAnimations;
            var requested = new[] { part.openTake, part.closeTake };
            var takes = new List<ModelImporterClipAnimation>();
            foreach (string name in requested)
            {
                var matches = defaults.Where(c => Matches(c.takeName, name) || Matches(c.name, name)).ToArray();
                Require(matches.Length == 1, path + ": expected one take " + name + "; available: " +
                    string.Join(", ", defaults.Select(c => c.takeName + " / " + c.name)));
                var clip = matches[0];
                clip.name = name;
                clip.loop = false;
                clip.loopTime = false;
                clip.loopPose = false;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionXZ = true;
                clip.keepOriginalPositionY = true;
                Require(clip.lastFrame > clip.firstFrame, name + ": empty take.");
                takes.Add(clip);
            }
            importer.clipAnimations = takes.ToArray();
            importer.SaveAndReimport();
        }

        static bool Matches(string value, string expected)
        {
            return value == expected || (!string.IsNullOrEmpty(value) &&
                (value.EndsWith("|" + expected, StringComparison.Ordinal) ||
                 value.EndsWith("::" + expected, StringComparison.Ordinal)));
        }
        static AnimationClip UniqueClip(AnimationClip[] clips, string name)
        {
            var matches = clips.Where(c => c.name == name).ToArray();
            Require(matches.Length == 1, "Missing or ambiguous imported clip: " + name);
            return matches[0];
        }
        static AnimationClip ExtractClip(AnimationClip source, string name, string generated)
        {
            var clip = new AnimationClip { name = name, frameRate = source.frameRate, legacy = false };
            int count = 0;
            foreach (var sourceBinding in AnimationUtility.GetCurveBindings(source))
            {
                if (sourceBinding.type != typeof(Transform) || LastSegment(sourceBinding.path) != "Motion") continue;
                var binding = sourceBinding;
                binding.path = "Motion";
                AnimationUtility.SetEditorCurve(clip, binding, CloneCurve(AnimationUtility.GetEditorCurve(source, sourceBinding)));
                count++;
            }
            Require(count > 0 && clip.length > 0, name + ": no Motion transform animation was imported.");
            clip.EnsureQuaternionContinuity();
            SetNonLooping(clip);
            Require(AnimationUtility.GetCurveBindings(clip).All(b => b.path == "Motion" && b.type == typeof(Transform)),
                name + ": contains a non-independent binding.");
            return SaveClip(clip, generated + "/Animations/" + name + ".anim");
        }
        static AnimationCurve CloneCurve(AnimationCurve source)
        {
            return new AnimationCurve(source.keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever };
        }
        static AnimationClip MakePose(AnimationClip source, float time, string name, string generated)
        {
            var pose = new AnimationClip { name = name, frameRate = source.frameRate, legacy = false };
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                float value = AnimationUtility.GetEditorCurve(source, binding).Evaluate(time);
                AnimationUtility.SetEditorCurve(pose, binding, AnimationCurve.Constant(0, 1 / source.frameRate, value));
            }
            pose.EnsureQuaternionContinuity();
            SetNonLooping(pose);
            return SaveClip(pose, generated + "/Animations/" + name + ".anim");
        }
        static void SetNonLooping(AnimationClip clip)
        {
            clip.wrapMode = WrapMode.ClampForever;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }
        static AnimationClip SaveClip(AnimationClip clip, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null) { AssetDatabase.CreateAsset(clip, path); return clip; }
            EditorUtility.CopySerialized(clip, existing);
            Object.DestroyImmediate(clip);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        static string[] BindingNames(AnimationClip clip)
        {
            return AnimationUtility.GetCurveBindings(clip).Select(b => b.propertyName).OrderBy(s => s).ToArray();
        }

        static AnimatorController MakeController(PartAssets a, string generated)
        {
            string path = generated + "/Controllers/" + a.spec.id + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            Require(controller.layers.Length == 1, "Generated controller has unexpected layers: " + path);
            var machine = controller.layers[0].stateMachine;
            foreach (var transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
            foreach (var transition in machine.entryTransitions) machine.RemoveEntryTransition(transition);
            foreach (var state in machine.states) machine.RemoveState(state.state);
            foreach (var child in machine.stateMachines) machine.RemoveStateMachine(child.stateMachine);
            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            controller.AddParameter(OpenParameter, AnimatorControllerParameterType.Bool);
            var closed = State(machine, "Closed", a.closedPose, new Vector3(0, 0));
            var opening = State(machine, "Opening", a.open, new Vector3(250, 0));
            var open = State(machine, "OpenIdle", a.openPose, new Vector3(250, 100));
            var closing = State(machine, "Closing", a.close, new Vector3(0, 100));
            machine.defaultState = closed;
            Transition(closed, opening, false, true);
            Transition(opening, open, true, null);
            Transition(open, closing, false, false);
            Transition(closing, closed, true, null);
            EditorUtility.SetDirty(controller);
            return controller;
        }
        static AnimatorState State(AnimatorStateMachine machine, string name, Motion clip, Vector3 position)
        {
            var state = machine.AddState(name, position);
            state.motion = clip;
            state.writeDefaultValues = false;
            return state;
        }
        static void Transition(AnimatorState from, AnimatorState to, bool atEnd, bool? value)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = atEnd;
            transition.exitTime = 1;
            transition.hasFixedDuration = true;
            transition.duration = 0;
            transition.offset = 0;
            transition.canTransitionToSelf = false;
            transition.interruptionSource = TransitionInterruptionSource.None;
            if (value.HasValue)
                transition.AddCondition(value.Value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, OpenParameter);
        }

        static GameObject BuildGroup(string id, string package, string generated, Dictionary<string, Group> groups,
            Dictionary<string, PartAssets> parts, Dictionary<string, GameObject> built, HashSet<string> visiting, BuildReport report)
        {
            if (built.TryGetValue(id, out var prefab)) return prefab;
            Require(groups.TryGetValue(id, out var group), "Unknown attached group: " + id);
            Require(visiting.Add(id), "Attachment dependency cycle at " + id);
            foreach (var attachment in group.attachments ?? Array.Empty<Attachment>())
                BuildGroup(attachment.groupId, package, generated, groups, parts, built, visiting, report);
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = InstantiateModel(Resolve(package, group.model), preview);
                root.name = id;
                root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;
                RemoveAnimationComponents(root);
                foreach (var spec in group.components ?? Array.Empty<Part>())
                {
                    var assets = parts[spec.id];
                    var socket = UniqueTransform(root.transform, spec.socket);
                    var instance = InstantiateModel(Resolve(package, spec.model), preview);
                    instance.name = spec.id;
                    Mount(instance.transform, socket);
                    RemoveAnimationComponents(instance);
                    var motion = UniqueTransform(instance.transform, "Motion");
                    Require(motion.parent != null, spec.id + ": Motion needs a fixed parent.");
                    assets.report.importedAncestors = AncestorReports(motion, instance.transform);
                    assets.report.socketTransform = DescribeTransform(socket, root.transform);
                    NormalizeMountedFrame(instance);
                    assets.report.mountedAncestors = AncestorReports(motion, instance.transform);
                    ValidatePart(instance, motion, assets);
                    var animator = motion.parent.gameObject.AddComponent<Animator>();
                    animator.runtimeAnimatorController = assets.controller;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    assets.report.animatorPath = AnimationUtility.CalculateTransformPath(animator.transform, root.transform);
                }
                foreach (var attachment in group.attachments ?? Array.Empty<Attachment>())
                {
                    var socket = UniqueTransform(root.transform, attachment.socket);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(built[attachment.groupId], preview);
                    instance.name = attachment.groupId;
                    Mount(instance.transform, socket);
                    NormalizeMountedFrame(instance);
                }
                foreach (var spec in group.components ?? Array.Empty<Part>())
                {
                    var instance = UniqueTransform(root.transform, spec.id);
                    var motion = UniqueTransform(instance, "Motion");
                    ValidateController(root, motion, motion.parent.GetComponent<Animator>(), parts[spec.id]);
                }
                var bounds = ExactGeometryBounds(root);
                Require(bounds.size.magnitude > 0.01f && MaxDimension(bounds.size) < 10,
                    id + ": unexpected prefab geometry dimensions: " + bounds.size);
                bool boundsMatch = Vector3.Distance(bounds.center, group.expectedBoundsCenterUnity) < 0.003f &&
                    Vector3.Distance(bounds.size, group.expectedBoundsSizeUnity) < 0.003f;
                if (group.expectedBoundsSizeUnity.sqrMagnitude > 0)
                    Require(boundsMatch, id + ": assembled vertex bounds differ from Blender. " +
                        "Actual center/size " + bounds.center.ToString("F5") + "/" + bounds.size.ToString("F5") +
                        "; expected " + group.expectedBoundsCenterUnity.ToString("F5") + "/" +
                        group.expectedBoundsSizeUnity.ToString("F5"));
                string prefabPath = generated + "/Prefabs/" + id + ".prefab";
                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                Require(success && prefab != null, "Could not save " + prefabPath);
                built.Add(id, prefab);
                report.groups.Add(new GroupReport {
                    id = id, prefab = prefabPath, geometrySizeMetres = bounds.size,
                    geometryCenterMetres = bounds.center, expectedCenterMetres = group.expectedBoundsCenterUnity,
                    expectedSizeMetres = group.expectedBoundsSizeUnity, boundsMatchSource = boundsMatch,
                    independentAnimators = root.GetComponentsInChildren<Animator>(true).Length,
                    importedFrames = root.GetComponentsInChildren<Transform>(true)
                        .Where(t => t == root.transform || t.name == "AssetRoot")
                        .Select(t => DescribeTransform(t, root.transform)).ToArray()
                });
                visiting.Remove(id);
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        static GameObject InstantiateModel(string path, Scene scene)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(source != null, "Missing model: " + path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            return instance;
        }
        static void RemoveAnimationComponents(GameObject root)
        {
            foreach (var animator in root.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animator);
            foreach (var animation in root.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(animation);
        }
        static void Mount(Transform item, Transform socket)
        {
            item.SetParent(socket, false);
            item.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            item.localScale = Vector3.one;
        }
        static void NormalizeMountedFrame(GameObject instance)
        {
            // Each FBX has one fixed AssetRoot carrying Blender -> Unity's axis conversion.
            // A socket is already inside its furniture's AssetRoot. Retaining a second
            // conversion here would tip the attached part and its animation by 90 degrees.
            // Motion and all mesh/child transforms stay in the shared imported local basis.
            var frame = instance.transform.Find("AssetRoot");
            Require(frame != null, instance.name + ": missing top-level AssetRoot conversion frame.");
            Require(frame.localPosition.sqrMagnitude < 0.000001f &&
                Vector3.Distance(frame.localScale, Vector3.one) < 0.0002f,
                instance.name + ": AssetRoot contains unexpected translation or unit scaling.");
            frame.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            frame.localScale = Vector3.one;
        }
        static Transform UniqueTransform(Transform root, string name)
        {
            var found = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            Require(found.Length == 1, root.name + ": expected one node named " + name + "; found " + found.Length);
            return found[0];
        }
        static void ValidatePart(GameObject instance, Transform motion, PartAssets assets)
        {
            var rest = Pose.Read(motion);
            var target = motion.parent.gameObject;
            try
            {
                assets.open.SampleAnimation(target, 0);
                var closed = Pose.Read(motion);
                Vector3 closedWorld = motion.position;
                assets.open.SampleAnimation(target, assets.open.length);
                var opened = Pose.Read(motion);
                Vector3 travelWorld = motion.position - closedWorld;
                assets.close.SampleAnimation(target, 0);
                var closeStart = Pose.Read(motion);
                assets.close.SampleAnimation(target, assets.close.length);
                var closeEnd = Pose.Read(motion);
                Require(SamePose(closed, closeEnd) && SamePose(opened, closeStart),
                    assets.spec.id + ": Open/Close endpoints do not match.");
                float translation = Vector3.Distance(closed.position, opened.position);
                float rotation = Quaternion.Angle(closed.rotation, opened.rotation);
                Require(translation > 0.0001f || rotation > 0.01f, assets.spec.id + ": animation does not move Motion.");
                Require(translation < 2 && rotation <= 180.01f, assets.spec.id + ": motion scale is unreasonable.");
                closed.Apply(motion);
                var bounds = GeometryBounds(instance);
                Require(MaxDimension(bounds.size) > 0.005f && MaxDimension(bounds.size) < 4,
                    assets.spec.id + ": unexpected geometry dimensions: " + bounds.size);
                var r = assets.report;
                r.closedPosition = closed.position;
                r.openPosition = opened.position;
                r.translationMetres = translation;
                r.rotationDegrees = rotation;
                r.geometrySizeMetres = bounds.size;
                r.endpointsMatch = true;
                r.worldTravelMetres = travelWorld;
                if (assets.spec.id.Contains("_Drawer"))
                {
                    r.drawerTravelIsOutward = Mathf.Abs(travelWorld.x) < 0.001f &&
                        Mathf.Abs(travelWorld.y) < 0.001f && travelWorld.z < -0.05f;
                    Require(r.drawerTravelIsOutward, assets.spec.id +
                        ": drawer should travel horizontally outward (-Z), got " + travelWorld);
                }
                rest = closed;
            }
            finally { rest.Apply(motion); }
        }
        static void ValidateController(GameObject furniture, Transform motion, Animator animator, PartAssets assets)
        {
            // Exercise the actual generated state machine, including independent IsOpen state.
            // Every transform outside this component's moving subtree must remain unchanged.
            var fixedTransforms = furniture.GetComponentsInChildren<Transform>(true)
                .Where(t => t != motion && !t.IsChildOf(motion))
                .ToDictionary(t => t, Pose.Read);
            var closed = Pose.Read(motion);
            assets.open.SampleAnimation(animator.gameObject, assets.open.length);
            var opened = Pose.Read(motion);
            closed.Apply(motion);
            try
            {
                animator.Rebind();
                animator.Update(0);
                Require(SamePose(Pose.Read(motion), closed), assets.spec.id + ": controller does not start closed.");
                animator.SetBool(OpenParameter, true);
                Advance(animator, assets.open.length + 0.2f);
                Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.OpenIdle") &&
                    SamePose(Pose.Read(motion), opened), assets.spec.id + ": controller failed to open and hold.");
                VerifyFixed(fixedTransforms, assets.spec.id);
                animator.SetBool(OpenParameter, false);
                Advance(animator, assets.close.length + 0.2f);
                Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Closed") &&
                    SamePose(Pose.Read(motion), closed), assets.spec.id + ": controller failed to close and hold.");
                VerifyFixed(fixedTransforms, assets.spec.id);
                assets.report.controllerPlaybackVerified = true;
                assets.report.unrelatedTransformsUnchanged = true;
            }
            finally
            {
                animator.SetBool(OpenParameter, false);
                animator.Rebind();
                animator.Update(0);
                closed.Apply(motion);
            }
        }
        static void Advance(Animator animator, float seconds)
        {
            const float dt = 1f / 60f;
            for (int i = 0; i < Mathf.CeilToInt(seconds / dt); ++i) animator.Update(dt);
        }
        static void VerifyFixed(Dictionary<Transform, Pose> poses, string id)
        {
            foreach (var item in poses)
                Require(SamePose(item.Value, Pose.Read(item.Key)), id + ": unexpectedly moved " + item.Key.name);
        }
        static bool SamePose(Pose a, Pose b)
        {
            return Vector3.Distance(a.position, b.position) < 0.0002f &&
                Quaternion.Angle(a.rotation, b.rotation) < 0.05f && Vector3.Distance(a.scale, b.scale) < 0.0002f;
        }
        static Bounds GeometryBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Require(renderers.Length > 0, root.name + ": no rendered geometry.");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
        static Bounds ExactGeometryBounds(GameObject root)
        {
            bool any = false;
            var bounds = new Bounds();
            var worldToRoot = root.transform.worldToLocalMatrix;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var matrix = worldToRoot * filter.transform.localToWorldMatrix;
                // The editor-specific API also supports imported meshes with Read/Write disabled.
                using (var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh))
                using (var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp))
                {
                    data[0].GetVertices(vertices);
                    for (int i = 0; i < vertices.Length; ++i)
                    {
                        var point = matrix.MultiplyPoint3x4(vertices[i]);
                        if (!any) { bounds = new Bounds(point, Vector3.zero); any = true; }
                        else bounds.Encapsulate(point);
                    }
                }
            }
            Require(any, root.name + ": no vertices for exact assembly bounds validation.");
            return bounds;
        }
        static float MaxDimension(Vector3 v) { return Mathf.Max(v.x, Mathf.Max(v.y, v.z)); }
        static TransformReport DescribeTransform(Transform value, Transform root)
        {
            return new TransformReport {
                path = AnimationUtility.CalculateTransformPath(value, root),
                position = value.localPosition, eulerAngles = value.localEulerAngles, scale = value.localScale
            };
        }
        static TransformReport[] AncestorReports(Transform value, Transform root)
        {
            var result = new List<TransformReport>();
            for (Transform t = value; t != null; t = t == root ? null : t.parent)
                result.Add(DescribeTransform(t, root));
            return result.ToArray();
        }
        static string LastSegment(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash < 0 ? path : path.Substring(slash + 1);
        }
        static bool IsSafeName(string value)
        {
            return !string.IsNullOrEmpty(value) && value != "." && value != ".." &&
                value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !value.Contains("/") && !value.Contains("\\");
        }
        static string Resolve(string package, string relative)
        {
            Require(!string.IsNullOrEmpty(relative) && !Path.IsPathRooted(relative), "Expected a package-relative asset path.");
            string path = package + "/" + relative.Replace('\\', '/');
            string full = Path.GetFullPath(Absolute(path));
            Require(full.StartsWith(Path.GetFullPath(Absolute(package)) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase), "Asset path escapes the package: " + relative);
            Require(File.Exists(full), "Missing file: " + path);
            return path;
        }
        static string Absolute(string assetPath)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
