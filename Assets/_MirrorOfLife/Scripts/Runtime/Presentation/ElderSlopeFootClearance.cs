using System.Collections.Generic;
using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>
    /// Optional scene presentation correction. SideCharacterVisual owns the base
    /// alignment and SideMotor owns all movement; this only lifts the visual on slopes.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SideCharacterVisual))]
    [DefaultExecutionOrder(200)]
    public sealed class ElderSlopeFootClearance : MonoBehaviour
    {
        public SideCharacterVisual characterVisual;
        public SideMotor motor;
        public Animator animator;

        [Header("Slope clearance (world units)")]
        [Range(1f, 45f)] public float minimumSlopeAngle = 8f;
        [Range(45f, 85f)] public float maximumSlopeAngle = 70f;
        [Tooltip("Extra sole clearance over the physical surface. Also covers the thin decorative ramp coping.")]
        [Range(-.01f, .05f)] public float soleClearance = .02f;
        [Range(.01f, .4f)] public float maximumLift = .24f;
        [Min(.001f)] public float liftSmoothTime = .003f;
        [Min(.001f)] public float settleSmoothTime = .025f;
        [Min(.1f)] public float probeStartHeight = .4f;
        [Min(.2f)] public float probeDistance = .9f;
        [Tooltip("Ignore shelves above the feet. This is measured from the gameplay feet root.")]
        [Min(.05f)] public float maximumSurfaceRise = .3f;
        [Range(0f, .1f)] public float toeForwardProbe = .035f;

        [Header("One-time shoe sole capture")]
        [Tooltip("Capture real skinned shoe vertices once standing still on flat ground. No mesh baking is done during walking.")]
        public bool calibrateOnFlatIdle = true;
        [Min(0f)] public float calibrationSettleTime = .15f;
        [Tooltip("Minimum height of the shoe vertex band retained for the dynamic sole envelope.")]
        [Range(.005f, .06f)] public float soleVertexBand = .025f;
        [Tooltip("Cache the full lower shoe shell, including rims that can become the lowest edge when the foot rotates.")]
        [Range(.04f, .25f)] public float shoeEdgeHeight = .25f;
        [Range(.25f, 1f)] public float minimumFootBoneWeight = .25f;
        [Tooltip("Used before flat-ground calibration or when the character starts on a slope.")]
        [Range(0f, .25f)] public float fallbackFootBoneHeight = .075f;
        [Range(0f, .15f)] public float fallbackToeBoneHeight = .025f;

        public float CurrentLift { get { return currentLift; } }
        public bool HasSlopeSupport { get; private set; }
        public bool HasCalibratedFeet { get; private set; }
        public int CachedSoleSampleCount { get { return solePoints.Count; } }

        private readonly Transform[] samples = new Transform[4];
        private readonly List<SolePoint> solePoints = new List<SolePoint>(18);
        private readonly List<SkinSource> skinSources = new List<SkinSource>();
        private readonly RaycastHit[] groundHits = new RaycastHit[64];
        private const int SoleBinCount = 32;
        private readonly Vector3[] lowestBinPoints = new Vector3[SoleBinCount];
        private readonly bool[] occupiedBins = new bool[SoleBinCount];
        private Vector3[] soleWorldPoints = new Vector3[0];
        private bool attemptedSoleCapture;
        private Transform boundRoot, appliedRoot;
        private Animator boundAnimator;
        private Vector3 appliedLocalOffset, lastAppliedLocalPosition;
        private float currentLift, liftVelocity, flatIdleTime;

        private struct SolePoint
        {
            public SkinSource source;
            public int vertexIndex;
            public Vector3 vertex;
            public BoneWeight weights;
        }
        private sealed class SkinSource
        {
            public Transform[] bones;
            public Matrix4x4[] bindposes, matrices;
            public bool[] needed;
        }
        private struct SoleCandidate
        {
            public SolePoint point;
            public Vector3 worldPoint;
        }

        private void Awake() { ResolveReferences(); }
        private void OnEnable() { ResolveReferences(); }

        private void ResolveReferences()
        {
            if (characterVisual == null) characterVisual = GetComponent<SideCharacterVisual>();
            if (motor == null && characterVisual != null) motor = characterVisual.motor;
            if (motor == null) motor = GetComponent<SideMotor>();
            if (animator == null && characterVisual != null) animator = characterVisual.animator;
            Transform root = characterVisual != null ? characterVisual.facingRoot : null;
            if (root == boundRoot && animator == boundAnimator) return;
            RemoveOwnOffset();
            boundRoot = root;
            boundAnimator = animator;
            samples[0] = FindBone(HumanBodyBones.LeftFoot, "foot_l");
            samples[1] = FindBone(HumanBodyBones.RightFoot, "foot_r");
            samples[2] = FindBone(HumanBodyBones.LeftToes, "ball_l");
            samples[3] = FindBone(HumanBodyBones.RightToes, "ball_r");
            solePoints.Clear();
            soleWorldPoints = new Vector3[0];
            skinSources.Clear();
            attemptedSoleCapture = false;
            currentLift = liftVelocity = flatIdleTime = 0f;
            HasCalibratedFeet = false;
        }

        private Transform FindBone(HumanBodyBones bone, string fallbackName)
        {
            if (animator == null) return null;
            if (animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman)
            {
                Transform result = animator.GetBoneTransform(bone);
                if (result != null) return result;
            }
            foreach (Transform candidate in animator.GetComponentsInChildren<Transform>(true))
                if (candidate.name == fallbackName) return candidate;
            return null;
        }

        // Clear our previous addition before animation evaluation. The base visual
        // script will then write its ordinary alignment in LateUpdate at order 100.
        private void Update() { RemoveOwnOffset(); }

        private void LateUpdate()
        {
            ResolveReferences();
            RemoveOwnOffset();
            HasSlopeSupport = false;
            if (boundRoot == null || characterVisual == null || !characterVisual.isActiveAndEnabled ||
                motor == null || motor.session == null || motor.session.State == null || !motor.session.SideRunning ||
                !motor.Grounded || motor.VerticalSpeed > 0f)
            {
                ResetLift();
                return;
            }

            RaycastHit centre;
            bool hasCentre = Probe(motor.transform.position, out centre);
            if (hasCentre) HasSlopeSupport = IsSlope(centre.normal);
            int supported = 0;
            float wantedLift = 0f;
            if (solePoints.Count > 0)
            {
                UpdateSkinMatrices();
                float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
                for (int i = 0; i < solePoints.Count; i++)
                {
                    Vector3 point = soleWorldPoints[i] = SkinPoint(solePoints[i]);
                    minX = Mathf.Min(minX, point.x);
                    maxX = Mathf.Max(maxX, point.x);
                }
                for (int i = 0; i < SoleBinCount; i++) occupiedBins[i] = false;
                float width = Mathf.Max(.0001f, maxX - minX);
                for (int i = 0; i < soleWorldPoints.Length; i++)
                {
                    Vector3 point = soleWorldPoints[i];
                    int bin = Mathf.Clamp(Mathf.FloorToInt((point.x - minX) / width * SoleBinCount), 0, SoleBinCount - 1);
                    if (!occupiedBins[bin] || point.y < lowestBinPoints[bin].y)
                    { occupiedBins[bin] = true; lowestBinPoints[bin] = point; }
                }
                // The side terrain is constant across Z. Rebuild its lower shoe
                // envelope after skinning, so animation can change which rim is lowest.
                // This costs at most 32 sole rays, regardless of mesh vertex count.
                for (int i = 0; i < SoleBinCount; i++)
                {
                    if (!occupiedBins[i]) continue;
                    Vector3 point = lowestBinPoints[i];
                    AccumulateSupport(point, point.y, ref supported, ref wantedLift);
                }
            }
            else
            {
                // Conservative fallback only until the real soles can be captured.
                // Never infer an ankle-to-sole constant from an animated root pose.
                float facing = Mathf.Abs(boundRoot.forward.x) > .01f ? Mathf.Sign(boundRoot.forward.x) : 1f;
                for (int i = 0; i < samples.Length; i++)
                {
                    if (samples[i] == null) continue;
                    Vector3 point = samples[i].position;
                    if (i >= 2) point.x += facing * toeForwardProbe;
                    float height = i < 2 ? fallbackFootBoneHeight : fallbackToeBoneHeight;
                    AccumulateSupport(point, samples[i].position.y - height, ref supported, ref wantedLift);
                }
            }

            if (!HasSlopeSupport)
            {
                TryCaptureSoles(hasCentre, supported);
                // No retained lift on flat ground, even after leaving a crest.
                currentLift = liftVelocity = 0f;
                return;
            }

            flatIdleTime = 0f;
            if (supported == 0) { ResetLift(); return; }
            wantedLift = Mathf.Clamp(wantedLift, 0f, maximumLift);
            float smoothing = wantedLift > currentLift ? liftSmoothTime : settleSmoothTime;
            currentLift = Mathf.Clamp(Mathf.SmoothDamp(currentLift, wantedLift, ref liftVelocity,
                Mathf.Max(.001f, smoothing), Mathf.Infinity, Time.deltaTime), 0f, maximumLift);
            if (currentLift <= .00001f) return;
            appliedRoot = boundRoot;
            appliedLocalOffset = boundRoot.parent != null
                ? boundRoot.parent.InverseTransformVector(Vector3.up * currentLift)
                : Vector3.up * currentLift;
            boundRoot.localPosition += appliedLocalOffset;
            lastAppliedLocalPosition = boundRoot.localPosition;
        }

        private bool Probe(Vector3 point, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            Vector3 origin = point + Vector3.up * probeStartHeight;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits,
                probeDistance, motor.groundMask, QueryTriggerInteraction.Ignore);
            // Dense overlap is unusual; avoid silently omitting the true floor if the buffer fills.
            RaycastHit[] hits = groundHits;
            if (count == groundHits.Length)
            { hits = Physics.RaycastAll(origin, Vector3.down, probeDistance, motor.groundMask, QueryTriggerInteraction.Ignore); count = hits.Length; }
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = hits[i];
                if (candidate.collider == null || candidate.collider.transform.IsChildOf(motor.transform) ||
                    candidate.distance >= nearest || candidate.point.y > motor.transform.position.y + maximumSurfaceRise ||
                    Vector3.Angle(candidate.normal, Vector3.up) > maximumSlopeAngle) continue;
                nearest = candidate.distance;
                hit = candidate;
            }
            return nearest < float.PositiveInfinity;
        }

        private bool IsSlope(Vector3 normal)
        {
            float angle = Vector3.Angle(normal, Vector3.up);
            return angle >= minimumSlopeAngle && angle <= maximumSlopeAngle;
        }

        private void AccumulateSupport(Vector3 point, float soleY, ref int supported, ref float wantedLift)
        {
            RaycastHit hit;
            if (!Probe(point, out hit)) return;
            supported++;
            HasSlopeSupport |= IsSlope(hit.normal);
            wantedLift = Mathf.Max(wantedLift, hit.point.y + soleClearance - soleY);
        }

        private void TryCaptureSoles(bool hasCentre, int supported)
        {
            if (attemptedSoleCapture || animator == null || !hasCentre || supported < 2 ||
                (calibrateOnFlatIdle && (Mathf.Abs(motor.HorizontalSpeed) > .03f ||
                    Mathf.Abs(motor.MoveIntent) > .01f)))
            { flatIdleTime = 0f; return; }
            flatIdleTime += Time.deltaTime;
            if (flatIdleTime < calibrationSettleTime || animator.IsInTransition(0)) return;
            attemptedSoleCapture = true;
            var left = new List<SoleCandidate>();
            var right = new List<SoleCandidate>();
            foreach (SkinnedMeshRenderer renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null) continue;
                var baked = new Mesh();
                try
                {
                    // Bake without renderer scale; TransformPoint applies the complete hierarchy exactly once.
                    renderer.BakeMesh(baked, false);
                    Vector3[] vertices = baked.vertices;
                    Vector3[] originalVertices = renderer.sharedMesh.vertices;
                    BoneWeight[] weights = renderer.sharedMesh.boneWeights;
                    Transform[] bones = renderer.bones;
                    Matrix4x4[] bindposes = renderer.sharedMesh.bindposes;
                    if (weights.Length != vertices.Length || originalVertices.Length != vertices.Length ||
                        bindposes.Length != bones.Length) continue;
                    var source = new SkinSource { bones = bones, bindposes = bindposes,
                        matrices = new Matrix4x4[bones.Length], needed = new bool[bones.Length] };
                    skinSources.Add(source);
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Transform anchor;
                        int side = FootSide(weights[i], bones, out anchor);
                        if (side < 0 || anchor == null) continue;
                        var candidate = new SoleCandidate { point = new SolePoint { source = source,
                            vertexIndex = i, vertex = originalVertices[i], weights = weights[i] },
                            worldPoint = renderer.transform.TransformPoint(vertices[i]) };
                        (side == 0 ? left : right).Add(candidate);
                    }
                }
                catch (UnityException) { /* A non-readable optional mesh must not break player movement. */ }
                finally { Destroy(baked); }
            }
            CacheLowShoeVertices(left);
            CacheLowShoeVertices(right);
            soleWorldPoints = new Vector3[solePoints.Count];
            HasCalibratedFeet = solePoints.Count > 0;
        }

        private int FootSide(BoneWeight weights, Transform[] bones, out Transform anchor)
        {
            float left = 0f, right = 0f, leftStrongest = 0f, rightStrongest = 0f;
            Transform leftBone = null, rightBone = null;
            AddWeight(weights.boneIndex0, weights.weight0, bones, ref left, ref right,
                ref leftStrongest, ref rightStrongest, ref leftBone, ref rightBone);
            AddWeight(weights.boneIndex1, weights.weight1, bones, ref left, ref right,
                ref leftStrongest, ref rightStrongest, ref leftBone, ref rightBone);
            AddWeight(weights.boneIndex2, weights.weight2, bones, ref left, ref right,
                ref leftStrongest, ref rightStrongest, ref leftBone, ref rightBone);
            AddWeight(weights.boneIndex3, weights.weight3, bones, ref left, ref right,
                ref leftStrongest, ref rightStrongest, ref leftBone, ref rightBone);
            bool isLeft = left >= right;
            anchor = isLeft ? leftBone : rightBone;
            return Mathf.Max(left, right) >= minimumFootBoneWeight ? (isLeft ? 0 : 1) : -1;
        }

        private void AddWeight(int index, float weight, Transform[] bones,
            ref float left, ref float right, ref float leftStrongest, ref float rightStrongest,
            ref Transform leftBone, ref Transform rightBone)
        {
            if (weight <= 0f || index < 0 || index >= bones.Length || bones[index] == null) return;
            Transform bone = bones[index];
            if (samples[0] != null && (bone == samples[0] || bone.IsChildOf(samples[0])))
            {
                left += weight;
                if (weight > leftStrongest) { leftStrongest = weight; leftBone = bone; }
            }
            if (samples[1] != null && (bone == samples[1] || bone.IsChildOf(samples[1])))
            {
                right += weight;
                if (weight > rightStrongest) { rightStrongest = weight; rightBone = bone; }
            }
        }

        private void CacheLowShoeVertices(List<SoleCandidate> candidates)
        {
            if (candidates.Count == 0) return;
            float minimumY = float.PositiveInfinity;
            for (int i = 0; i < candidates.Count; i++)
                minimumY = Mathf.Min(minimumY, candidates[i].worldPoint.y);
            float upperY = minimumY + Mathf.Max(soleVertexBand, shoeEdgeHeight);
            // Do not select static extrema: mixed-bone animation changes the shoe
            // convex hull. Keep every lower-shoe vertex and bin its current pose.
            foreach (SoleCandidate candidate in candidates)
                if (candidate.worldPoint.y <= upperY) AddSolePoint(candidate);
        }

        private void AddSolePoint(SoleCandidate candidate)
        {
            foreach (SolePoint existing in solePoints)
                if (existing.source == candidate.point.source && existing.vertexIndex == candidate.point.vertexIndex) return;
            SolePoint point = candidate.point;
            BoneWeight w = point.weights;
            MarkBone(point.source, w.boneIndex0, w.weight0);
            MarkBone(point.source, w.boneIndex1, w.weight1);
            MarkBone(point.source, w.boneIndex2, w.weight2);
            MarkBone(point.source, w.boneIndex3, w.weight3);
            solePoints.Add(point);
        }

        private static void MarkBone(SkinSource source, int index, float weight)
        {
            if (weight > 0f && index >= 0 && index < source.needed.Length) source.needed[index] = true;
        }

        private void UpdateSkinMatrices()
        {
            foreach (SkinSource source in skinSources)
                for (int i = 0; i < source.bones.Length; i++)
                    if (source.needed[i] && source.bones[i] != null)
                        source.matrices[i] = source.bones[i].localToWorldMatrix * source.bindposes[i];
        }

        private static Vector3 SkinPoint(SolePoint point)
        {
            BoneWeight w = point.weights;
            return WeightedPoint(point, w.boneIndex0, w.weight0) + WeightedPoint(point, w.boneIndex1, w.weight1) +
                WeightedPoint(point, w.boneIndex2, w.weight2) + WeightedPoint(point, w.boneIndex3, w.weight3);
        }

        private static Vector3 WeightedPoint(SolePoint point, int index, float weight)
        {
            if (weight <= 0f || index < 0 || index >= point.source.matrices.Length) return Vector3.zero;
            return point.source.matrices[index].MultiplyPoint3x4(point.vertex) * weight;
        }

        private void RemoveOwnOffset()
        {
            if (appliedRoot != null &&
                (appliedRoot.localPosition - lastAppliedLocalPosition).sqrMagnitude < .00000001f)
                appliedRoot.localPosition -= appliedLocalOffset;
            // If another owner replaced the position, it already removed our addition.
            appliedRoot = null;
            appliedLocalOffset = Vector3.zero;
        }

        private void ResetLift()
        {
            currentLift = liftVelocity = flatIdleTime = 0f;
        }

        private void OnDisable()
        {
            RemoveOwnOffset();
            ResetLift();
            HasSlopeSupport = false;
        }
    }
}
