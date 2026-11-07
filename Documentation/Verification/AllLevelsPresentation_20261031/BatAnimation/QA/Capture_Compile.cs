using UnityEngine; using UnityEditor; using System.Linq; public static class AdultBatCaptureCheck { public static object Run(){
// PLAY MODE ONLY. Samples the real retargeted Animator and held visual.
// Changes are temporary; coordinator stops Play afterward. Never saves assets/scenes.
if(!UnityEditor.EditorApplication.isPlaying)throw new System.Exception("Play Mode required");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Level03")throw new System.Exception("Level03 required");
var s=UnityEngine.Object.FindFirstObjectByType<MirrorOfLife.GameSession>();
if(s==null||s.IsTransitioning||s.IsChangingScene)throw new System.Exception("Settled session required");
var swing=s.side.GetComponent<MirrorOfLife.AdultBatSwingVisual>();if(swing==null||swing.animator==null)throw new System.Exception("Installed adult swing required");
s.enabled=false;s.side.enabled=false;s.room.enabled=false;
if(s.input!=null)s.input.enabled=false;
if(s.sideInteractor!=null)s.sideInteractor.enabled=false;
if(s.checkpoints!=null&&s.checkpoints.interactor!=null)s.checkpoints.interactor.enabled=false;
s.CompleteTransition(MirrorOfLife.WorldMode.Side);s.State.Acquire("baseball_bat");
swing.bat.strikeKey=UnityEngine.InputSystem.Key.None;
swing.character.FaceWorldDirection(1);
var a=swing.animator;a.applyRootMotion=false;a.speed=1;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
int layer=a.GetLayerIndex(swing.actionLayerName);if(layer<0)throw new System.Exception("Missing action layer");
a.SetFloat("MoveSpeed",0);a.SetFloat("VerticalSpeed",0);a.SetBool("Grounded",true);a.Play("Idle",0,0);a.SetLayerWeight(layer,0);a.Update(0);
swing.heldBatVisual.SetActive(true);
var originalRoot=s.side.transform.position;var originalRotation=s.side.transform.rotation;
var hand=a.GetBoneTransform(HumanBodyBones.RightHand);var upper=a.GetBoneTransform(HumanBodyBones.RightUpperArm);var spine=a.GetBoneTransform(HumanBodyBones.Spine);
var records=new System.Collections.Generic.List<object>();
string folder="E:/Portfolio4/Documentation/Verification/AllLevelsPresentation_20261031/BatAnimation/Screenshots/";System.IO.Directory.CreateDirectory(folder);
var cameraObject=new GameObject("__AdultBatSamplingCamera");cameraObject.hideFlags=HideFlags.HideAndDontSave;
var camera=cameraObject.AddComponent<Camera>();camera.CopyFrom(s.sideCamera);camera.enabled=false;
var data=cameraObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();var sourceData=s.sideCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();if(sourceData!=null)UnityEditor.EditorUtility.CopySerialized(sourceData,data);
data.renderPostProcessing=false;data.renderShadows=false;data.volumeTrigger=cameraObject.transform;
camera.orthographic=true;camera.orthographicSize=1.10f;camera.aspect=16f/9f;camera.rect=new Rect(0,0,1,1);camera.targetTexture=null;
camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.32f,.40f,.46f,1);camera.cullingMask=1<<s.side.gameObject.layer;camera.nearClipPlane=.05f;camera.farClipPlane=20f;
var target=originalRoot+new Vector3(.18f,.76f,0);cameraObject.transform.SetPositionAndRotation(target-Vector3.forward*6,Quaternion.identity);
var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);rt.Create();var previous=RenderTexture.active;
System.Func<Vector3,float[]> vec=v=>new[]{v.x,v.y,v.z};
System.Action<string,float> capture=(label,seconds)=>{
 if(Vector3.Distance(s.side.transform.position,originalRoot)>.001f||Quaternion.Angle(s.side.transform.rotation,originalRotation)>.01f)throw new System.Exception("Animation moved gameplay root");
 UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=rt});
 RenderTexture.active=rt;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
 try{tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();System.IO.File.WriteAllBytes(folder+label+".png",tex.EncodeToPNG());}finally{UnityEngine.Object.DestroyImmediate(tex);}
 var bounds=new Bounds(hand.position,Vector3.zero);foreach(var renderer in swing.heldBatVisual.GetComponentsInChildren<Renderer>(true))bounds.Encapsulate(renderer.bounds);
 records.Add(new{label=label,seconds=seconds,handPosition=vec(hand.position),handUp=vec(hand.up),handForward=vec(hand.forward),batBoundsMin=vec(bounds.min),batBoundsMax=vec(bounds.max),upperArmEuler=vec(upper.localEulerAngles),spineEuler=vec(spine.localEulerAngles),actionNormalizedTime=a.GetCurrentAnimatorStateInfo(layer).normalizedTime,actionWeight=a.GetLayerWeight(layer),rootUnchanged=true});
};
try{
 capture("01_IdleHolding",0);
 swing.bat.PresentSwing(originalRoot+Vector3.right*3+Vector3.up*.8f);
 if(!swing.IsSwinging)throw new System.Exception("Real presentation event did not start swing");
 a.SetLayerWeight(layer,1);a.Update(0);capture("02_Windup_000",0);
 float previousTime=0;var times=new[]{.18f,.32f,.70f,1.30f};var labels=new[]{"03_Strike_018","04_FollowThrough_032","05_Recovery_070","06_Recovery_130"};
 for(int i=0;i<times.Length;i++){a.Update(times[i]-previousTime);previousTime=times[i];capture(labels[i],times[i]);}
 a.Update(.25f);a.SetLayerWeight(layer,0);a.Update(0);capture("07_Recovered_155",1.55f);
}finally{RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(cameraObject);}
var result=new{scene=scene.name,temporaryPlayState=true,sceneSaved=false,rightHand=hand.name,fingerBonesAvailable=a.GetBoneTransform(HumanBodyBones.RightIndexProximal)!=null&&a.GetBoneTransform(HumanBodyBones.RightLittleProximal)!=null,heldLocalPosition=vec(swing.heldBatVisual.transform.localPosition),heldLocalEuler=vec(swing.heldBatVisual.transform.localEulerAngles),heldLocalScale=vec(swing.heldBatVisual.transform.localScale),samples=records};
System.IO.File.WriteAllText("Documentation/Verification/AllLevelsPresentation_20261031/BatAnimation/SwingCaptureReceipt.json",Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return result;

}}