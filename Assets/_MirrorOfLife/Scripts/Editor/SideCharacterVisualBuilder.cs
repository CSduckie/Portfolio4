using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife.Editor
{
    public static class SideCharacterVisualBuilder
    {
        public const string AnimationRoot = FoundationBuilder.Root + "/Art/Animation";
        public const string ControllerPath = AnimationRoot + "/AC_SchoolBoy.controller";
        public const string SourceAvatarPath = AnimationRoot + "/Mixamo/CH36_TPoseAvatar.asset";
        public const string VisualPath = FoundationBuilder.Root + "/Prefabs/Player/PF_SchoolBoyVisual.prefab";
        public const string SourcePath = "Assets/Synty/PolygonTown/Prefabs/Characters/SM_Chr_SchoolBoy_01.prefab";

        public const string SourceTPosePath = AnimationRoot + "/Mixamo/CH36_TPose.fbx";

        [MenuItem("Tools/Mirror Of Life/Character/Reimport Mixamo From T-Pose")]
        public static void ReimportFromTPose()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before reimporting animations.");
            var source = AssetDatabase.LoadAllAssetsAtPath(SourceTPosePath).OfType<Avatar>().FirstOrDefault();
            if (source == null || !source.isHuman || !source.isValid)
                throw new InvalidOperationException("Missing official Mixamo T-pose Avatar: " + SourceTPosePath);
            var shared = AssetDatabase.LoadAssetAtPath<Avatar>(SourceAvatarPath);
            if (shared == null)
            {
                shared = UnityEngine.Object.Instantiate(source);
                AssetDatabase.CreateAsset(shared, SourceAvatarPath);
            }
            else EditorUtility.CopySerialized(source, shared);
            shared.name = "CH36_TPoseAvatar";
            EditorUtility.SetDirty(shared);
            AssetDatabase.SaveAssets();
            foreach (var file in new[] { "BreathingIdle", "Running", "Jump", "FallingIdle" })
                ConfigureImport(file, file != "Jump");
        }

        public static void ConfigureImport(string file, bool loop)
        {
            string path = AnimationRoot + "/Mixamo/" + file + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Missing Mixamo source: " + path);
            importer.animationType = ModelImporterAnimationType.Human;
            // Animation-only FBXs have posed reference skeletons, including the torso.
            // Use the official full-body T-pose; never derive the source Avatar from a motion frame.
            var sourceAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(SourceAvatarPath);
            if (sourceAvatar == null || !sourceAvatar.isValid || !sourceAvatar.isHuman)
                throw new InvalidOperationException("Missing calibrated Mixamo source Avatar: " + SourceAvatarPath);
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.SaveAndReimport();
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = file;
                clip.loopTime = loop; clip.loopPose = loop;
                clip.lockRootRotation = true; clip.keepOriginalOrientation = true;
                clip.lockRootPositionXZ = true; clip.keepOriginalPositionXZ = true;
                clip.lockRootHeightY = true; clip.heightFromFeet = true;
                if (file == "Jump")
                {
                    // The motor jumps immediately: omit the captured anticipation and landing.
                    clip.firstFrame = 21f; clip.lastFrame = 31f;
                    clip.lockRootHeightY = false; clip.keepOriginalPositionY = false;
                }
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
        static AnimationClip Clip(string file)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(AnimationRoot + "/Mixamo/" + file + ".fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null || !clip.isHumanMotion) throw new InvalidOperationException("Invalid humanoid animation: " + file);
            return clip;
        }
        public static void BuildAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                throw new InvalidOperationException("Controller already exists. Edit it instead of rebuilding.");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            var sm = controller.layers[0].stateMachine;
            var idle = sm.AddState("Idle"); idle.motion = Clip("BreathingIdle");
            var run = sm.AddState("Run"); run.motion = Clip("Running");
            var jump = sm.AddState("Jump"); jump.motion = Clip("Jump");
            var fall = sm.AddState("Fall"); fall.motion = Clip("FallingIdle");
            sm.defaultState = idle;
            Transition(idle,run).AddCondition(AnimatorConditionMode.Greater,.08f,"MoveSpeed");
            Transition(run,idle).AddCondition(AnimatorConditionMode.Less,.08f,"MoveSpeed");
            foreach (var ground in new[]{idle,run})
            {
                var up = Transition(ground,jump);
                up.AddCondition(AnimatorConditionMode.IfNot,0f,"Grounded");
                up.AddCondition(AnimatorConditionMode.Greater,.05f,"VerticalSpeed");
                var down = Transition(ground,fall);
                down.AddCondition(AnimatorConditionMode.IfNot,0f,"Grounded");
                down.AddCondition(AnimatorConditionMode.Less,.05f,"VerticalSpeed");
            }
            var apex = Transition(jump,fall);
            apex.AddCondition(AnimatorConditionMode.Less,0f,"VerticalSpeed");
            apex.AddCondition(AnimatorConditionMode.IfNot,0f,"Grounded");
            var lift = Transition(fall,jump);
            lift.AddCondition(AnimatorConditionMode.Greater,.05f,"VerticalSpeed");
            lift.AddCondition(AnimatorConditionMode.IfNot,0f,"Grounded");
            foreach (var air in new[]{jump,fall})
            {
                var land = Transition(air,idle); land.AddCondition(AnimatorConditionMode.If,0f,"Grounded");
            }
            var repeat = sm.AddAnyStateTransition(jump);
            repeat.hasExitTime=false; repeat.duration=.06f; repeat.canTransitionToSelf=true;
            repeat.AddCondition(AnimatorConditionMode.If,0f,"Jump");
            EditorUtility.SetDirty(controller);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            var root = new GameObject("PF_SchoolBoyVisual");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source,root.transform);
                model.name = "SchoolBoy";
                var animator = model.GetComponent<Animator>();
                animator.runtimeAnimatorController=controller; animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=2;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                { r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false; }
                PrefabUtility.SaveAsPrefabAsset(root,VisualPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
        }
        static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to)
        {
            var t=from.AddTransition(to); t.hasExitTime=false; t.duration=.10f;
            t.hasFixedDuration=true; return t;
        }
        public static void Apply(SideMotor motor)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath);
            if (asset==null) return; // Foundation can still be built before the art package is installed.
            var root=motor.transform.Find("SchoolBoyVisual");
            if (root==null)
            {
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(asset,motor.transform);
                visual.name="SchoolBoyVisual"; root=visual.transform;
            }
            var cc=motor.GetComponent<CharacterController>();
            var animator=root.GetComponentInChildren<Animator>();
            var mesh=root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .First(r=>r.gameObject.activeSelf && r.enabled);
            var driver=motor.GetComponent<SideCharacterVisual>();
            if(driver==null) driver=motor.gameObject.AddComponent<SideCharacterVisual>();
            // Art scale is independent of collision tolerance; a smaller capsule
            // must never shrink the already established character silhouette.
            float worldHeight=driver.visualHeight;
            float modelScale=worldHeight/mesh.sharedMesh.bounds.size.y;
            var parentScale=motor.transform.lossyScale;
            root.localPosition=new Vector3(cc.center.x,cc.center.y-cc.height*.5f,cc.center.z);
            root.localRotation=Quaternion.Euler(0,90,0);
            root.localScale=new Vector3(modelScale/Mathf.Abs(parentScale.x),
                modelScale/Mathf.Abs(parentScale.y),modelScale/Mathf.Abs(parentScale.z));
            animator.transform.localPosition=Vector3.up*(-mesh.sharedMesh.bounds.min.y);
            animator.applyRootMotion=false;
            driver.motor=motor; driver.animator=animator; driver.facingRoot=root;
            foreach(var name in new[]{"Body","Head"})
            {
                var old=motor.transform.Find(name);
                if(old!=null) {old.gameObject.SetActive(false);Record(old.gameObject);}
            }
            Record(root);Record(animator);Record(driver);
        }
        static void Record(UnityEngine.Object value)
        {
            EditorUtility.SetDirty(value);
            if(PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }
    }
}
