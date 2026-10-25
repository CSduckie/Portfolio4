using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace MirrorOfLife.Tests
{
    public sealed class HumanoidRetargetingTests
    {
        const string Root="Assets/_MirrorOfLife/Art/Animation/";
        const string AvatarPath=Root+"Mixamo/CH36_TPoseAvatar.asset";
        const string VisualRoot="Assets/_MirrorOfLife/Prefabs/Player/";
        [Test] public void EveryMixamoClipUsesTheCalibratedSourceAvatar()
        {
            var avatar=AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
            Assert.IsNotNull(avatar);Assert.IsTrue(avatar.isHuman&&avatar.isValid);
            foreach(var name in new[]{"BreathingIdle","Running","Jump","FallingIdle"})
            {
                var importer=(ModelImporter)AssetImporter.GetAtPath(Root+"Mixamo/"+name+".fbx");
                Assert.AreEqual(ModelImporterAvatarSetup.CopyFromOther,importer.avatarSetup,name);
                Assert.AreSame(avatar,importer.sourceAvatar,name);
            }
        }
        [TestCase("Son","Idle","BreathingIdle")]
        [TestCase("Son","Run","Running")]
        [TestCase("Son","Jump","Jump")]
        [TestCase("Son","Fall","FallingIdle")]
        [TestCase("SchoolBoy","Idle","BreathingIdle")]
        [TestCase("SchoolBoy","Run","Running")]
        [TestCase("SchoolBoy","Jump","Jump")]
        [TestCase("SchoolBoy","Fall","FallingIdle")]
        [TestCase("Father","Idle","BreathingIdle")]
        [TestCase("Father","Run","Running")]
        [TestCase("Father","Jump","Jump")]
        [TestCase("Father","Fall","FallingIdle")]
        public void RetargetedKneesPreserveSourceBendThroughoutTheClip(string model,string state,string file)
        {
            var preview=new PreviewRenderUtility();
            try
            {
                var source=preview.InstantiatePrefabInScene(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Mixamo/"+file+".fbx"));
                var target=InstantiateVisual(preview,model);
                var a=source.GetComponentInChildren<Animator>();
                if(a==null)a=source.AddComponent<Animator>();
                a.avatar=AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
                var b=target.GetComponentInChildren<Animator>();
                var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root+"AC_SchoolBoy.controller");
                foreach(var animator in new[]{a,b})
                {
                    animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.Rebind();
                    animator.SetBool("Grounded",state=="Idle"||state=="Run");
                    animator.SetFloat("MoveSpeed",state=="Run"?1:0);
                    animator.SetFloat("VerticalSpeed",state=="Fall"?-1:1);
                }
                for(int i=0;i<=64;i++)
                {
                    float phase=i/64f;
                    a.Play(state,0,phase);a.Update(0);
                    b.Play(state,0,phase);b.Update(0);
                    foreach(bool left in new[]{true,false})
                    {
                        float original=Bend(a,left),retargeted=Bend(b,left);
                        string context=model+" "+file+" "+(left?"left":"right")+" phase="+phase+
                            " original="+original+" retargeted="+retargeted;
                        Assert.Less(Mathf.Abs(Mathf.DeltaAngle(original,retargeted)),8f,context);
                        if(state=="Run")Assert.GreaterOrEqual(retargeted,-3f,"Inverse knee bend: "+context);
                    }
                }
            }
            finally {preview.Cleanup();}
        }
        [Test]
        public void SharedReferencePoseMatchesOfficialMixamoTPose()
        {
            // An independently downloaded T-pose catches common source/target offsets
            // that a comparison between two animations using the same bad Avatar misses.
            var official=AssetDatabase.LoadAllAssetsAtPath(Root+"Mixamo/CH36_TPose.fbx").OfType<Avatar>().Single();
            var shared=AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
            var expected=official.humanDescription.skeleton.ToDictionary(b=>b.name);
            var actual=shared.humanDescription.skeleton;
            Assert.AreEqual(expected.Count,actual.Length);
            foreach(var bone in actual)
            {
                Assert.IsTrue(expected.ContainsKey(bone.name),bone.name);
                var reference=expected[bone.name];
                Assert.Less(Vector3.Distance(reference.position,bone.position),.00001f,bone.name+" position");
                Assert.Less(Quaternion.Angle(reference.rotation,bone.rotation),.05f,bone.name+" rotation");
                Assert.Less(Vector3.Distance(reference.scale,bone.scale),.00001f,bone.name+" scale");
            }
        }

        [TestCase("Son",90f)]
        [TestCase("Son",-90f)]
        [TestCase("SchoolBoy",90f)]
        [TestCase("SchoolBoy",-90f)]
        [TestCase("Father",90f)]
        [TestCase("Father",-90f)]
        public void IdleRemainsUprightAndFeetStayNearTheFloor(string model,float yaw)
        {
            var preview=new PreviewRenderUtility();
            var baked=new Mesh();
            try
            {
                var target=InstantiateVisual(preview,model);
                target.transform.rotation=Quaternion.Euler(0,yaw,0);
                var animator=target.GetComponentInChildren<Animator>();
                var skin=target.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.enabled&&r.gameObject.activeInHierarchy);
                animator.applyRootMotion=false;
                animator.Rebind();
                animator.SetBool("Grounded",true);
                animator.SetFloat("MoveSpeed",0);
                float lowest=float.PositiveInfinity,highest=float.NegativeInfinity;
                for(int i=0;i<=64;i++)
                {
                    float phase=i/64f;
                    animator.Play("Idle",0,phase);animator.Update(0);
                    var hips=animator.GetBoneTransform(HumanBodyBones.Hips);
                    var neck=animator.GetBoneTransform(HumanBodyBones.Neck);
                    var head=animator.GetBoneTransform(HumanBodyBones.Head);
                    Assert.Less(Vector3.Angle(target.transform.up,head.position-hips.position),10f,
                        model+" yaw="+yaw+" Idle torso leans too far at phase "+phase);
                    Assert.Less(Vector3.Angle(target.transform.up,head.position-neck.position),20f,
                        model+" yaw="+yaw+" Idle head tilts too far at phase "+phase);
                    skin.BakeMesh(baked);
                    float bottom=float.PositiveInfinity;
                    foreach(var vertex in baked.vertices)
                        bottom=Mathf.Min(bottom,target.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex)).y);
                    Assert.That(bottom,Is.InRange(-.03f,.06f),model+" yaw="+yaw+" Idle mesh ground clearance at phase "+phase);
                    lowest=Mathf.Min(lowest,bottom);highest=Mathf.Max(highest,bottom);
                }
                Assert.Less(highest-lowest,.015f,model+" yaw="+yaw+" Idle feet move vertically instead of resting on the floor.");
            }
            finally {Object.DestroyImmediate(baked);preview.Cleanup();}
        }

        static GameObject InstantiateVisual(PreviewRenderUtility preview,string model)
        {
            string path=VisualRoot+"PF_"+model+"Visual.prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab,model+" visual prefab is missing: "+path);
            var target=preview.InstantiatePrefabInScene(prefab);
            var animator=target.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator,model+" Animator is missing.");
            Assert.IsNotNull(animator.avatar,model+" Avatar is missing.");
            Assert.IsTrue(animator.avatar.isHuman&&animator.avatar.isValid,model+" requires a valid Human Avatar.");
            Assert.IsFalse(animator.applyRootMotion,model+" must disable root motion in the prefab.");
            var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root+"AC_SchoolBoy.controller");
            Assert.IsNotNull(controller,model+" shared animation controller is missing.");
            Assert.AreSame(controller,animator.runtimeAnimatorController,model+" must retain AC_SchoolBoy before test sampling.");
            return target;
        }

        static float Bend(Animator animator,bool left)
        {
            var hip=animator.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
            var knee=animator.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
            var foot=animator.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
            return Vector3.SignedAngle(knee.position-hip.position,foot.position-knee.position,animator.transform.right);
        }
    }
}
