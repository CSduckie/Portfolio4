using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MirrorOfLife
{
    /// <summary>Presentation-only walking and smoking for the boss; the puzzle remains authoritative.</summary>
    [DefaultExecutionOrder(180)]
    [AddComponentMenu("Mirror Of Life/Presentation/Adult Boss Smoking Visual")]
    public sealed class AdultBossSmokingVisual : MonoBehaviour
    {
        public GameSession session;
        public Animator animator;
        public Transform visualRoot;
        [Min(.1f)] public float walkSpeed = .9f;
        [Min(0f)] public float lightSeconds = .75f;
        [Min(1f)] public float smokingCycleSeconds = 3.2f;
        [Min(1f)] public float turnDegreesPerSecond = 360f;
        [Range(0, 25)] public float smokingWristBendDegrees = 10f;
        public bool HasStarted { get; private set; }
        public bool IsWalking { get { return phase == Phase.Walking; } }
        public bool IsSmoking { get { return phase == Phase.Smoking; } }
        public int AnimationStartedCount { get; private set; }
        public float AnimationElapsed { get; private set; }
        public Vector3 TargetPosition { get; private set; }
        public GameObject Cigarette { get { return cigarette; } }
        public ParticleSystem Smoke { get { return smoke; } }
        public float RightWristBendDegrees
        {
            get
            {
                Transform wrist = Bone(HumanBodyBones.RightHand), elbow = Bone(HumanBodyBones.RightLowerArm);
                if (wrist == null || elbow == null) return 0;
                return Vector3.Angle(wrist.position - elbow.position, RightPalmDirection());
            }
        }

        enum Phase { Waiting, Lighting, Walking, Smoking }
        Phase phase;
        readonly Dictionary<HumanBodyBones, Transform> bones = new Dictionary<HumanBodyBones, Transform>();
        readonly Dictionary<Transform, Quaternion> restRotations = new Dictionary<Transform, Quaternion>();
        bool initialized;
        Vector3 initialPosition, hipsPosition;
        Quaternion initialFacing;
        float phaseElapsed, walkClock, height = 1.28f;
        float handGripLength;
        GameObject cigarette;
        ParticleSystem smoke;
        Material paperMaterial, filterMaterial, emberMaterial, smokeMaterial;
        Texture2D smokeTexture;
        Transform rightIndex, rightIndexMiddle, rightIndexTip, rightFingers, rightFingersMiddle, rightFingersTip, rightThumb;

        void Awake() { Initialize(); }

        void Initialize()
        {
            if (initialized) return;
            if (session == null) session = GetComponent<AdultBossInteraction>()?.session;
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (visualRoot == null && animator != null) visualRoot = animator.transform;
            initialPosition = transform.position;
            initialFacing = visualRoot != null ? visualRoot.localRotation : Quaternion.identity;
            if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            {
                foreach (HumanBodyBones id in Enum.GetValues(typeof(HumanBodyBones)))
                {
                    if (id == HumanBodyBones.LastBone) continue;
                    Transform bone = animator.GetBoneTransform(id);
                    if (bone == null) continue;
                    bones[id] = bone;
                    if (!restRotations.ContainsKey(bone)) restRotations.Add(bone, bone.localRotation);
                }
                // This NPC has its own pose driver. Never feed a player controller or root motion into it.
                animator.applyRootMotion = false;
                animator.enabled = false;
                Transform hips = Bone(HumanBodyBones.Hips);
                if (hips != null) hipsPosition = hips.localPosition;
                Transform head = Bone(HumanBodyBones.Head), foot = Bone(HumanBodyBones.LeftFoot);
                if (head != null && foot != null) height = Mathf.Max(.5f, head.position.y - foot.position.y + .13f);
                CaptureGripBones();
                BuildProps();
            }
            initialized = true;
        }

        public void PlayWalkAndSmoke(Vector3 target)
        {
            Initialize();
            if (HasStarted) return;
            HasStarted = true;
            TargetPosition = target;
            phase = lightSeconds > 0 ? Phase.Lighting : Phase.Walking;
            phaseElapsed = AnimationElapsed = walkClock = 0;
            AnimationStartedCount++;
            if (cigarette != null) cigarette.SetActive(true);
        }

        /// <summary>Restoring a completed puzzle must never replay the lending sequence.</summary>
        public void SetCompleted(Vector3 target)
        {
            Initialize();
            if (HasStarted) return;
            HasStarted = true;
            TargetPosition = target;
            transform.position = target;
            phase = Phase.Smoking;
            phaseElapsed = 0;
            FaceSmokingSpot(true);
            if (cigarette != null) cigarette.SetActive(true);
        }

        public void ResetPresentation()
        {
            Initialize();
            if (!HasStarted) return;
            HasStarted = false;
            phase = Phase.Waiting;
            phaseElapsed = AnimationElapsed = walkClock = 0;
            transform.position = initialPosition;
            if (visualRoot != null) visualRoot.localRotation = initialFacing;
            if (cigarette != null) cigarette.SetActive(false);
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        bool Running
        {
            get { return session != null && session.State != null && session.State.Mode == WorldMode.Side && session.SideRunning; }
        }

        void Update()
        {
            Initialize();
            if (session == null) session = GetComponent<AdultBossInteraction>()?.session;
            if (smoke != null)
            {
                if (!Running && smoke.isPlaying) smoke.Pause();
                else if (Running && HasStarted && smoke.isPaused) smoke.Play();
            }
            if (!Running || !HasStarted) return;
            float dt = Time.deltaTime;
            AnimationElapsed += dt;
            phaseElapsed += dt;
            if (phase == Phase.Lighting && phaseElapsed >= lightSeconds)
            { phase = Phase.Walking; phaseElapsed = 0; }
            if (phase == Phase.Walking)
            {
                Vector3 direction = TargetPosition - transform.position;
                direction.y = 0;
                if (visualRoot != null && direction.sqrMagnitude > .0001f)
                {
                    Quaternion facing = Quaternion.LookRotation(direction.normalized, Vector3.up);
                    visualRoot.rotation = Quaternion.RotateTowards(visualRoot.rotation, facing, turnDegreesPerSecond * dt);
                }
                transform.position = Vector3.MoveTowards(transform.position, TargetPosition, Mathf.Max(.1f, walkSpeed) * dt);
                walkClock += dt * Mathf.Max(.1f, walkSpeed) / Mathf.Max(.1f, height) * 1.8f;
                if ((TargetPosition - transform.position).sqrMagnitude < .00001f)
                { transform.position = TargetPosition; phase = Phase.Smoking; phaseElapsed = 0; }
            }
            else if (phase == Phase.Smoking) FaceSmokingSpot(false);
        }

        void FaceSmokingSpot(bool immediate)
        {
            if (visualRoot == null) return;
            float facing = TargetPosition.x >= initialPosition.x ? 1 : -1;
            Quaternion target = Quaternion.LookRotation(new Vector3(facing, 0, -.18f), Vector3.up);
            visualRoot.rotation = immediate ? target : Quaternion.RotateTowards(visualRoot.rotation, target, turnDegreesPerSecond * Time.deltaTime);
        }

        void LateUpdate()
        {
            Initialize();
            if (visualRoot == null || bones.Count == 0) return;
            // Rebuild from the imported bind pose, so rotations never accumulate or drift.
            foreach (var pair in restRotations) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            Transform hips = Bone(HumanBodyBones.Hips);
            if (hips != null) hips.localPosition = hipsPosition;
            Vector3 forward = visualRoot.forward, right = visualRoot.right;
            float stride = phase == Phase.Walking ? Mathf.Sin(walkClock * Mathf.PI * 2) : 0;
            float legAngle = stride * 23;
            RotateWorld(HumanBodyBones.LeftUpperLeg, right, legAngle);
            RotateWorld(HumanBodyBones.RightUpperLeg, right, -legAngle);
            RotateWorld(HumanBodyBones.LeftLowerLeg, right, Mathf.Max(0, -stride) * 29);
            RotateWorld(HumanBodyBones.RightLowerLeg, right, Mathf.Max(0, stride) * 29);
            RotateWorld(HumanBodyBones.LeftFoot, right, -Mathf.Max(0, -stride) * 12);
            RotateWorld(HumanBodyBones.RightFoot, right, -Mathf.Max(0, stride) * 12);
            if (hips != null && phase == Phase.Walking)
                hips.position += Vector3.up * (Mathf.Abs(Mathf.Sin(walkClock * Mathf.PI * 2)) * height * .012f);
            float breath = Mathf.Sin((HasStarted ? AnimationElapsed : 0) * 2.2f);
            RotateWorld(HumanBodyBones.Spine, right, -1.5f + breath * .45f);
            HangArm(false, -stride * 17);
            HangArm(true, stride * 17);
            float raise = 0;
            if (phase == Phase.Lighting) raise = Mathf.SmoothStep(0, 1, phaseElapsed / Mathf.Max(.1f, lightSeconds * .45f));
            else if (phase == Phase.Smoking)
            {
                float cycle = Mathf.Repeat(phaseElapsed / Mathf.Max(1, smokingCycleSeconds), 1);
                raise = cycle < .22f ? Mathf.SmoothStep(0, 1, cycle / .22f) :
                    cycle < .48f ? 1 : cycle < .7f ? 1 - Mathf.SmoothStep(0, 1, (cycle - .48f) / .22f) : 0;
            }
            PoseSmokingHand(raise, phase == Phase.Lighting);
            UpdateSmoke();
        }

        void HangArm(bool rightSide, float swing)
        {
            HumanBodyBones upperId = rightSide ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm;
            HumanBodyBones lowerId = rightSide ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm;
            HumanBodyBones handId = rightSide ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
            Transform upper = Bone(upperId), lower = Bone(lowerId), hand = Bone(handId);
            if (upper == null || lower == null || hand == null) return;
            Vector3 direction = Quaternion.AngleAxis(swing, visualRoot.right) * (-Vector3.up + visualRoot.forward * .08f);
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, direction) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, direction + visualRoot.forward * .12f) * lower.rotation;
        }

        Vector3 MouthPosition()
        {
            Transform head = Bone(HumanBodyBones.Head);
            return head != null ? head.position + Vector3.up * height * .035f + visualRoot.forward * height * .075f : transform.position + Vector3.up * height * .88f;
        }

        void PoseSmokingHand(float blend, bool lighting)
        {
            Transform hand = Bone(HumanBodyBones.RightHand);
            if (hand == null) return;
            Vector3 mouth = MouthPosition();
            // Solve to the grip, including the palm/finger length. This leaves the
            // wrist below the mouth and moves the elbow forward naturally, instead
            // of reaching the wrist to the lips and bending it ninety degrees.
            Vector3 gripTarget = mouth + visualRoot.forward * height * .025f - Vector3.up * height * .008f;
            SolveSmokingArm(gripTarget, blend);
            AlignSmokingWrist(mouth, blend);
            CurlGripFinger(rightIndex, 8); CurlGripFinger(rightIndexMiddle, 18); CurlGripFinger(rightIndexTip, 12);
            CurlGripFinger(rightFingers, 24); CurlGripFinger(rightFingersMiddle, 38); CurlGripFinger(rightFingersTip, 24);
            CurlGripFinger(rightThumb, 20);
            if (lighting)
            {
                Transform left = Bone(HumanBodyBones.LeftHand);
                if (left != null) SolveArm(false, Vector3.Lerp(left.position,
                    hand.position + visualRoot.forward * .035f - Vector3.up * .07f, blend), visualRoot.forward - Vector3.up * .3f);
            }
            if (cigarette != null)
            {
                // The cigarette follows the gripping hand, rather than being attached to the face.
                Vector3 grip = rightIndexMiddle != null && rightFingersMiddle != null ?
                    (rightIndexMiddle.position + rightFingersMiddle.position) * .5f : hand.position;
                Vector3 direction = Vector3.Slerp(visualRoot.forward, visualRoot.forward + Vector3.up * .06f, blend).normalized;
                cigarette.transform.position = grip - direction * .026f;
                cigarette.transform.rotation = Quaternion.FromToRotation(Vector3.up, direction);
            }
        }

        void SolveSmokingArm(Vector3 gripTarget, float blend)
        {
            Transform upper = Bone(HumanBodyBones.RightUpperArm), lower = Bone(HumanBodyBones.RightLowerArm), hand = Bone(HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null || blend <= 0) return;
            Quaternion upperStart = upper.localRotation, lowerStart = lower.localRotation;
            float upperLength = Vector3.Distance(upper.position, lower.position);
            float forearmAndPalm = Vector3.Distance(lower.position, hand.position) + handGripLength;
            Vector3 delta = gripTarget - upper.position;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - forearmAndPalm) + .0001f, upperLength + forearmAndPalm - .0001f);
            Vector3 line = delta.normalized;
            // Put the elbow in front and slightly outside the rib cage. The pole
            // remains stable through raising/lowering; no elbow flip near the chin.
            Vector3 pole = visualRoot.forward + visualRoot.right * .32f - Vector3.up * .28f;
            Vector3 bend = Vector3.ProjectOnPlane(pole, line).normalized;
            float along = (upperLength * upperLength - forearmAndPalm * forearmAndPalm + distance * distance) / (2 * distance);
            Vector3 elbowTarget = upper.position + line * along + bend * Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbowTarget - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, gripTarget - lower.position) * lower.rotation;
            Quaternion upperEnd = upper.localRotation, lowerEnd = lower.localRotation;
            upper.localRotation = Quaternion.Slerp(upperStart, upperEnd, blend);
            lower.localRotation = Quaternion.Slerp(lowerStart, lowerEnd, blend);
        }

        Vector3 RightPalmDirection()
        {
            Transform hand = Bone(HumanBodyBones.RightHand);
            if (hand == null) return Vector3.up;
            return rightIndex != null && rightFingers != null ?
                (rightIndex.position + rightFingers.position) * .5f - hand.position : hand.right;
        }

        void AlignSmokingWrist(Vector3 mouth, float blend)
        {
            Transform lower = Bone(HumanBodyBones.RightLowerArm), hand = Bone(HumanBodyBones.RightHand);
            if (lower == null || hand == null) return;
            Vector3 forearm = (hand.position - lower.position).normalized;
            Vector3 fingers = Vector3.RotateTowards(forearm, (mouth - hand.position).normalized,
                Mathf.Clamp(smokingWristBendDegrees, 0, 25) * Mathf.Deg2Rad * blend, 0);
            hand.rotation = Quaternion.FromToRotation(RightPalmDirection(), fingers) * hand.rotation;
            // A small forearm roll turns the palm toward the lips while retaining
            // the same wrist axis; this cannot introduce a sharp bend.
            Vector3 palmNormal = Vector3.ProjectOnPlane(hand.up, fingers).normalized;
            Vector3 desiredNormal = Vector3.ProjectOnPlane(-visualRoot.forward, fingers).normalized;
            if (desiredNormal.sqrMagnitude > .001f && palmNormal.sqrMagnitude > .001f)
                hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(palmNormal, desiredNormal, fingers) * blend, fingers) * hand.rotation;
        }

        void CaptureGripBones()
        {
            Transform hand = Bone(HumanBodyBones.RightHand);
            if (hand == null) return;
            foreach (Transform value in hand.GetComponentsInChildren<Transform>(true))
            {
                // The office rig combines middle/ring/little fingers into a single
                // chain; preserve that authored mesh instead of adding fake fingers.
                string name = value.name;
                if (name.StartsWith("IndexFinger_01", StringComparison.Ordinal)) rightIndex = value;
                else if (name.StartsWith("IndexFinger_02", StringComparison.Ordinal)) rightIndexMiddle = value;
                else if (name.StartsWith("IndexFinger_03", StringComparison.Ordinal)) rightIndexTip = value;
                else if (name.StartsWith("Finger_01", StringComparison.Ordinal)) rightFingers = value;
                else if (name.StartsWith("Finger_02", StringComparison.Ordinal)) rightFingersMiddle = value;
                else if (name.StartsWith("Finger_03", StringComparison.Ordinal)) rightFingersTip = value;
                else if (name.StartsWith("Thumb_02", StringComparison.Ordinal)) rightThumb = value;
                if (!restRotations.ContainsKey(value)) restRotations.Add(value, value.localRotation);
            }
            handGripLength = rightIndexMiddle != null && rightFingersMiddle != null ?
                Vector3.Distance(hand.position, (rightIndexMiddle.position + rightFingersMiddle.position) * .5f) : height * .07f;
        }

        void CurlGripFinger(Transform finger, float degrees)
        { if (finger != null) finger.localRotation *= Quaternion.AngleAxis(degrees, Vector3.forward); }

        void SolveArm(bool rightSide, Vector3 target, Vector3 bend)
        {
            Transform upper = Bone(rightSide ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform lower = Bone(rightSide ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform hand = Bone(rightSide ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null) return;
            Vector3 delta = target - upper.position;
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .0001f, a + b - .0001f);
            Vector3 line = delta.normalized;
            Vector3 perpendicular = Vector3.ProjectOnPlane(bend, line).normalized;
            float along = (a * a - b * b + distance * distance) / (2 * distance);
            Vector3 elbow = upper.position + line * along + perpendicular * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
        }

        Transform Bone(HumanBodyBones id) { Transform value; return bones.TryGetValue(id, out value) ? value : null; }
        void RotateWorld(HumanBodyBones id, Vector3 axis, float angle)
        { Transform value = Bone(id); if (value != null) value.rotation = Quaternion.AngleAxis(angle, axis) * value.rotation; }

        Material SolidMaterial(string name, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            material.color = color;
            return material;
        }

        void BuildProps()
        {
            paperMaterial = SolidMaterial("BossCigarette_Paper", new Color(.92f, .9f, .81f));
            filterMaterial = SolidMaterial("BossCigarette_Filter", new Color(.63f, .38f, .17f));
            emberMaterial = SolidMaterial("BossCigarette_Ember", new Color(1, .23f, .04f));
            cigarette = new GameObject("Boss_Cigarette"); cigarette.layer = visualRoot.gameObject.layer;
            cigarette.transform.SetParent(transform, false);
            cigarette.transform.localScale = Vector3.one * 1.25f;
            AddCylinder("Paper", new Vector3(0, .026f, 0), new Vector3(.009f, .022f, .009f), paperMaterial);
            AddCylinder("Filter", new Vector3(0, -.002f, 0), new Vector3(.009f, .007f, .009f), filterMaterial);
            AddCylinder("Ember", new Vector3(0, .049f, 0), new Vector3(.0095f, .002f, .0095f), emberMaterial);
            cigarette.SetActive(false);
            var smokeObject = new GameObject("Boss_Smoke"); smokeObject.layer = visualRoot.gameObject.layer;
            smokeObject.transform.SetParent(transform, false);
            smoke = smokeObject.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main; main.playOnAwake = false; main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // The mirror camera can be culled while the player is in the room or
            // an automated view is outside the boss. Pause only through Running,
            // never through ParticleSystem's automatic offscreen suspension.
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.07f, .13f);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f, .065f);
            main.startColor = new Color(.83f, .86f, .88f, .4f); main.maxParticles = 35;
            var emission = smoke.emission; emission.enabled = true; emission.rateOverTime = 0;
            var shape = smoke.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 13; shape.radius = .007f;
            var velocity = smoke.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .025f; velocity.y = .12f; velocity.z = 0;
            var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .4f, 1, 2.5f));
            var color = smoke.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.8f, .15f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            smokeTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "BossSmoke_SoftPuff", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            { float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude; pixels[y * 32 + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - radius), 1.8f)); }
            smokeTexture.SetPixels(pixels); smokeTexture.Apply(false, true);
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
            smokeMaterial = new Material(particleShader) { name = "BossSmoke_SoftTransparent", hideFlags = HideFlags.DontSave, renderQueue = 3000 };
            smokeMaterial.SetTexture("_BaseMap", smokeTexture); smokeMaterial.SetTexture("_MainTex", smokeTexture);
            smokeMaterial.SetColor("_BaseColor", Color.white);
            smokeMaterial.SetFloat("_Surface", 1); smokeMaterial.SetFloat("_Blend", 0);
            smokeMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); smokeMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            smokeMaterial.SetFloat("_ZWrite", 0); smokeMaterial.SetFloat("_Cull", 0);
            smokeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            smokeMaterial.SetOverrideTag("RenderType", "Transparent");
            var renderer = smoke.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.sortingOrder = 4;
        }

        void AddCylinder(string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder); part.name = name; part.layer = visualRoot.gameObject.layer;
            part.transform.SetParent(cigarette.transform, false); part.transform.localPosition = position; part.transform.localScale = scale;
            Collider collider = part.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            var renderer = part.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }

        void UpdateSmoke()
        {
            if (smoke == null) return;
            if (!Running)
            {
                var pausedEmission = smoke.emission; pausedEmission.rateOverTime = 0;
                return;
            }
            smoke.transform.position = MouthPosition() + visualRoot.forward * .035f;
            smoke.transform.rotation = Quaternion.LookRotation(Vector3.up + visualRoot.forward * .2f);
            float cycle = Mathf.Repeat(phaseElapsed / Mathf.Max(1, smokingCycleSeconds), 1);
            bool exhaling = phase == Phase.Smoking && cycle > .5f && cycle < .87f;
            var emission = smoke.emission; emission.rateOverTime = exhaling ? 13 : 0;
            if (Running && HasStarted && !smoke.isPlaying && !smoke.isPaused) smoke.Play();
        }

        void OnDestroy()
        {
            foreach (var value in new UnityEngine.Object[] { paperMaterial, filterMaterial, emberMaterial, smokeMaterial, smokeTexture })
                if (value != null) Destroy(value);
        }
    }
}
