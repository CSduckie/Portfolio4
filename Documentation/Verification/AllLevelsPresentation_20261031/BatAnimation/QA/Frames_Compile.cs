using UnityEngine; using UnityEditor; using System.Linq; public static class Check { public static object Run() {
// PLAY MODE ONLY. Every pose waits at least four REAL rendered player-loop frames.
// Changes are temporary; Stop Play restores the scene. Do not save while this runs.
if(!UnityEditor.EditorApplication.isPlaying)throw new System.Exception("Play Mode required");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Level03")throw new System.Exception("Level03 required");
var s=UnityEngine.Object.FindFirstObjectByType<MirrorOfLife.GameSession>();
if(s==null||s.IsTransitioning||s.IsChangingScene)throw new System.Exception("Settled session required");
var swing=s.side.GetComponent<MirrorOfLife.AdultBatSwingVisual>();if(swing==null||swing.animator==null)throw new System.Exception("Installed adult swing required");
string folder="E:/Portfolio4/Documentation/Verification/AllLevelsPresentation_20261031/BatAnimation/Screenshots/RealFrames/";
string receiptPath="E:/Portfolio4/Documentation/Verification/AllLevelsPresentation_20261031/BatAnimation/RealFrameCaptureReceipt.json";
System.IO.Directory.CreateDirectory(folder);
if(System.IO.File.Exists(receiptPath))System.IO.File.Delete(receiptPath);
s.enabled=false;s.side.enabled=false;s.room.enabled=false;if(s.input!=null)s.input.enabled=false;
if(s.sideInteractor!=null)s.sideInteractor.enabled=false;
if(s.checkpoints!=null&&s.checkpoints.interactor!=null)s.checkpoints.interactor.enabled=false;
s.CompleteTransition(MirrorOfLife.WorldMode.Side);s.State.Acquire("baseball_bat");
swing.bat.strikeKey=UnityEngine.InputSystem.Key.None;swing.character.FaceWorldDirection(1);
var a=swing.animator;int layer=a.GetLayerIndex(swing.actionLayerName);if(layer<0)throw new System.Exception("Missing action layer");
// Verify the real runtime presentation event first, then freeze presentation for diagnostic poses.
swing.bat.PresentSwing(s.side.transform.position+Vector3.right*3+Vector3.up*.8f);
if(!swing.IsSwinging)throw new System.Exception("Real presentation event did not start swing");
swing.enabled=false;swing.character.enabled=false;swing.heldBatVisual.SetActive(true);
a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
foreach(var skin in a.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
a.SetFloat("MoveSpeed",0);a.SetFloat("VerticalSpeed",0);a.SetBool("Grounded",true);
var originalRoot=s.side.transform.position;var originalRotation=s.side.transform.rotation;
var hand=a.GetBoneTransform(HumanBodyBones.RightHand);var upper=a.GetBoneTransform(HumanBodyBones.RightUpperArm);var spine=a.GetBoneTransform(HumanBodyBones.Spine);
var rig=UnityEngine.Object.FindFirstObjectByType<MirrorOfLife.CinemachineRig>();if(rig!=null)rig.enabled=false;
var brain=s.sideCamera.GetComponent<Unity.Cinemachine.CinemachineBrain>();if(brain!=null)brain.enabled=false;
if(s.presentation!=null)s.presentation.enabled=false;
// The ACTUAL GameView camera is temporarily close-framed, not a SceneView camera.
var camera=s.sideCamera;camera.enabled=true;camera.orthographic=true;camera.orthographicSize=1.10f;
camera.rect=new Rect(0,0,1,1);camera.targetTexture=null;camera.clearFlags=CameraClearFlags.SolidColor;
camera.backgroundColor=new Color(.32f,.40f,.46f,1);camera.cullingMask=1<<s.side.gameObject.layer;
camera.nearClipPlane=.05f;camera.farClipPlane=20f;
var target=originalRoot+new Vector3(.18f,.76f,0);camera.transform.SetPositionAndRotation(target-Vector3.forward*6,Quaternion.identity);
var data=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();if(data!=null){data.renderPostProcessing=false;data.renderShadows=false;}
var captureObject=new GameObject("__AdultBatRealFrameCapture");captureObject.hideFlags=HideFlags.HideAndDontSave;
var captureCamera=captureObject.AddComponent<Camera>();captureCamera.CopyFrom(camera);captureCamera.enabled=false;captureCamera.aspect=16f/9f;
captureObject.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);
var captureData=captureObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();if(data!=null)UnityEditor.EditorUtility.CopySerialized(data,captureData);
captureData.renderPostProcessing=false;captureData.renderShadows=false;
var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);rt.Create();
var records=new System.Collections.Generic.List<object>();System.Func<Vector3,float[]> vec=v=>new[]{v.x,v.y,v.z};
var labels=new[]{"01_IdleHolding","02_Windup_000","03_Strike_018","04_FollowThrough_032","05_Recovery_070","06_Recovery_130","07_Recovered_155"};
var times=new[]{-1f,0f,.18f,.32f,.70f,1.30f,1.55f};
int stage=-1;int poseFrame=Time.frameCount;int renderedFrame=-1;int gameFrames=0;bool awaitingScreenshot=false;bool finished=false;
double started=UnityEditor.EditorApplication.timeSinceStartup;bool wasBackground=Application.runInBackground;Application.runInBackground=true;
UnityEditor.EditorApplication.isPaused=false;
var gameViewType=typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");if(gameViewType!=null)UnityEditor.EditorWindow.GetWindow(gameViewType).Focus();
System.Action<UnityEngine.Rendering.ScriptableRenderContext,Camera> afterRender=(context,renderedCamera)=>{if(renderedCamera==camera){renderedFrame=Time.frameCount;gameFrames++;}};
UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=afterRender;
UnityEditor.EditorApplication.CallbackFunction tick=null;
System.Action<string> finish=error=>{
 if(finished)return;finished=true;UnityEditor.EditorApplication.update-=tick;UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=afterRender;
 Application.runInBackground=wasBackground;
 if(rt!=null){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(captureObject!=null)UnityEngine.Object.DestroyImmediate(captureObject);
 var result=new{complete=error==null,error=error,scene="Level03",temporaryPlayState=true,sceneSaved=false,gameCameraRenderCount=gameFrames,rightHand=hand==null?"destroyed":hand.name,heldLocalPosition=hand==null?null:vec(swing.heldBatVisual.transform.localPosition),heldLocalEuler=hand==null?null:vec(swing.heldBatVisual.transform.localEulerAngles),samples=records};
 System.IO.File.WriteAllText(receiptPath,Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));
};
System.Action<int> pose=index=>{
 stage=index;a.speed=1;a.Play("Idle",0,0);
 if(index==0||index==6){a.SetLayerWeight(layer,0);a.Update(0);}
 else {a.SetLayerWeight(layer,1);a.Play(swing.actionLayerName+"."+swing.swingStateName,layer,0);a.Update(0);if(times[index]>0)a.Update(times[index]);}
 a.speed=0;poseFrame=Time.frameCount;renderedFrame=-1;awaitingScreenshot=false;
};
tick=()=>{
 try{
  if(!UnityEditor.EditorApplication.isPlaying||a==null){finish("Play ended before capture completed");return;}
  if(UnityEditor.EditorApplication.timeSinceStartup-started>90){finish("Timed out waiting for real GameView frames; focus Game tab and keep editor playing");return;}
  if(stage<0){pose(0);return;}
  if(Time.frameCount-poseFrame<4||renderedFrame<poseFrame+3)return;
  string gamePath=folder+labels[stage]+"_GameView.png";
  if(awaitingScreenshot){
   if(!System.IO.File.Exists(gamePath)||Time.frameCount-poseFrame<7)return;
   if(stage==labels.Length-1){finish(null);return;}pose(stage+1);return;
  }
  if(Vector3.Distance(s.side.transform.position,originalRoot)>.001f||Quaternion.Angle(s.side.transform.rotation,originalRotation)>.01f)throw new System.Exception("Animation moved gameplay root");
  var previous=RenderTexture.active;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
  try{
   UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(captureCamera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=rt});
   RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();System.IO.File.WriteAllBytes(folder+labels[stage]+"_Closeup.png",tex.EncodeToPNG());
  }finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(tex);}
  if(System.IO.File.Exists(gamePath))System.IO.File.Delete(gamePath);ScreenCapture.CaptureScreenshot(gamePath);
  records.Add(new{label=labels[stage],seconds=times[stage],poseFrame=poseFrame,captureFrame=Time.frameCount,lastRealRenderFrame=renderedFrame,handPosition=vec(hand.position),handUp=vec(hand.up),handForward=vec(hand.forward),upperArmEuler=vec(upper.localEulerAngles),spineEuler=vec(spine.localEulerAngles),actionNormalizedTime=a.GetCurrentAnimatorStateInfo(layer).normalizedTime,actionWeight=a.GetLayerWeight(layer),gameViewPath=gamePath,rootUnchanged=true});
  awaitingScreenshot=true;
 }catch(System.Exception ex){finish(ex.ToString());}
};
UnityEditor.EditorApplication.update+=tick;
return new{started=true,receipt=receiptPath,folder=folder,instructions="Keep Play Mode and Game tab active. Each pose waits >=4 real player-loop frames, plus asynchronous GameView screenshot. Poll receipt before Stop."};

}}
