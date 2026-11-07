using UnityEngine; using UnityEditor; using System.Linq; public static class AdultBatInstallCheck { public static object Run(){
if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Use Edit Mode");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Level03")throw new System.Exception("Open Level03 before installation");
var session=UnityEngine.Object.FindFirstObjectByType<MirrorOfLife.GameSession>();
if(session==null||session.side==null)throw new System.Exception("Missing session/side motor");
var character=session.side.GetComponent<MirrorOfLife.SideCharacterVisual>();
if(character==null||character.animator==null||!character.animator.isHuman)throw new System.Exception("Existing humanoid character required");
var animator=character.animator;var bat=session.GetComponent<MirrorOfLife.BatController>();if(bat==null)throw new System.Exception("Existing bat controller required");
string art="Assets/_MirrorOfLife/Art/Animation/AdultBat";
System.IO.Directory.CreateDirectory(art+"/Animations");System.IO.Directory.CreateDirectory(art+"/Controllers");System.IO.Directory.CreateDirectory("Assets/_MirrorOfLife/Prefabs/Player/Equipment");
UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var imported=UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/_MirrorOfLife/Art/Animation/Quaternius/UAL2_Standard.fbx");
System.Func<string,AnimationClip> sourceClip=name=>System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<AnimationClip>(imported),c=>c.name==name||c.name.EndsWith("|"+name));
System.Func<string,string,AnimationClip> copyClip=(sourceAnimationName,name)=>{string path=art+"/Animations/"+name+".anim";var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationClip>(path);if(clip==null){clip=UnityEngine.Object.Instantiate(sourceClip(sourceAnimationName));clip.name=name;UnityEditor.AssetDatabase.CreateAsset(clip,path);}if(!clip.humanMotion)throw new System.Exception("Expected humanoid clip "+sourceAnimationName);return clip;};
var swing=copyClip("Sword_Regular_A","AdultBat_Swing");var recovery=copyClip("Sword_Regular_A_Rec","AdultBat_Recovery");
string controllerPath=art+"/Controllers/AC_AdultBat.controller";
var controller=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(controllerPath);
if(controller==null){string old=UnityEditor.AssetDatabase.GetAssetPath(animator.runtimeAnimatorController);if(string.IsNullOrEmpty(old)||!UnityEditor.AssetDatabase.CopyAsset(old,controllerPath))throw new System.Exception("Cannot clone existing locomotion controller");controller=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(controllerPath);}
int layer=-1;for(int i=0;i<controller.layers.Length;i++)if(controller.layers[i].name=="Bat Action")layer=i;
if(layer<0){controller.AddLayer("Bat Action");layer=controller.layers.Length-1;var layers=controller.layers;layers[layer].defaultWeight=0;layers[layer].blendingMode=UnityEditor.Animations.AnimatorLayerBlendingMode.Override;controller.layers=layers;}
var machine=controller.layers[layer].stateMachine;
System.Func<string,UnityEditor.Animations.AnimatorState> state=name=>{foreach(var child in machine.states)if(child.state.name==name)return child.state;return machine.AddState(name);};
var rest=state("Rest");var attack=state("Swing");var recover=state("Recover");machine.defaultState=rest;
rest.writeDefaultValues=false;attack.writeDefaultValues=false;recover.writeDefaultValues=false;attack.motion=swing;recover.motion=recovery;
if(attack.transitions.Length==0){var t=attack.AddTransition(recover);t.hasExitTime=true;t.exitTime=1;t.duration=0;t.hasFixedDuration=true;}
if(recover.transitions.Length==0){var t=recover.AddTransition(rest);t.hasExitTime=true;t.exitTime=1;t.duration=0;t.hasFixedDuration=true;}
UnityEditor.EditorUtility.SetDirty(controller);
var source=System.Linq.Enumerable.FirstOrDefault(UnityEngine.Object.FindObjectsByType<MirrorOfLife.LabInteractable>(FindObjectsInactive.Include,FindObjectsSortMode.None),p=>p.gameObject.scene==scene&&p.itemId=="baseball_bat"&&p.GetComponentsInChildren<MeshFilter>(true).Length>0);
if(source==null)throw new System.Exception("Current room bat visual missing");
var filters=source.GetComponentsInChildren<MeshFilter>(true);var sourceBounds=new Bounds();bool first=true;
foreach(var f in filters){if(f.sharedMesh==null)continue;var b=f.sharedMesh.bounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){var point=source.transform.InverseTransformPoint(f.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));if(first){sourceBounds=new Bounds(point,Vector3.zero);first=false;}else sourceBounds.Encapsulate(point);}}
if(first)throw new System.Exception("Source bat has no mesh");
var size=sourceBounds.size;int longAxis=size.x>size.y?0:1;if(size.z>size[longAxis])longAxis=2;
Vector3 sourceAxis=Vector3.zero;sourceAxis[longAxis]=1;
var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);if(hand==null)throw new System.Exception("Humanoid right hand missing");
var index=animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);var little=animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
Vector3 gripAxis=Vector3.up,gripPosition=Vector3.zero;
if(index!=null&&little!=null){gripAxis=hand.InverseTransformDirection(index.position-little.position).normalized;gripPosition=hand.InverseTransformPoint((index.position+little.position)*.5f)*.7f;}
var oldVisual=hand.Find("HeldBat_Adult");if(oldVisual!=null)UnityEditor.Undo.DestroyObjectImmediate(oldVisual.gameObject);
var held=new GameObject("HeldBat_Adult");UnityEditor.Undo.RegisterCreatedObjectUndo(held,"Attach adult held bat");held.layer=2;held.transform.SetParent(hand,false);held.transform.localPosition=gripPosition;held.transform.localRotation=Quaternion.FromToRotation(sourceAxis,gripAxis);
// Use the authored wooden bat, anchored 12% above its narrow handle end.
var grip=sourceBounds.center;grip[longAxis]=sourceBounds.min[longAxis]+sourceBounds.size[longAxis]*.12f;
var geometry=new GameObject("Geometry");geometry.layer=2;geometry.transform.SetParent(held.transform,false);geometry.transform.localPosition=-grip;
int meshCount=0;
foreach(var f in filters){var r=f.GetComponent<MeshRenderer>();if(f.sharedMesh==null||r==null)continue;var part=new GameObject(f.name);part.layer=2;part.transform.SetParent(geometry.transform,false);var matrix=source.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;part.transform.localPosition=matrix.GetColumn(3);part.transform.localRotation=matrix.rotation;part.transform.localScale=matrix.lossyScale;part.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;var renderer=part.AddComponent<MeshRenderer>();renderer.sharedMaterials=r.sharedMaterials;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;meshCount++;}
// Size relative to the player instead of the room pickup's original scale.
var skin=animator.GetComponentInChildren<SkinnedMeshRenderer>();float playerHeight=skin!=null?skin.bounds.size.y:1.3f;float desiredLength=Mathf.Clamp(playerHeight*.56f,.60f,.85f);
float inheritedScale=hand.TransformVector(held.transform.localRotation*sourceAxis).magnitude;
float scale=desiredLength/Mathf.Max(.001f,sourceBounds.size[longAxis]*inheritedScale);held.transform.localScale=Vector3.one*scale;
string heldPrefab="Assets/_MirrorOfLife/Prefabs/Player/Equipment/PF_AdultHeldBatVisual.prefab";UnityEditor.PrefabUtility.SaveAsPrefabAsset(held,heldPrefab);
UnityEditor.Undo.RecordObject(animator,"Assign adult bat action controller");animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
var presentation=session.side.GetComponent<MirrorOfLife.AdultBatSwingVisual>();if(presentation==null)presentation=UnityEditor.Undo.AddComponent<MirrorOfLife.AdultBatSwingVisual>(session.side.gameObject);
UnityEditor.Undo.RecordObject(presentation,"Bind adult humanoid bat swing");presentation.session=session;presentation.bat=bat;presentation.character=character;presentation.animator=animator;presentation.heldBatVisual=held;presentation.swingSeconds=swing.length;presentation.recoverySeconds=recovery.length;
held.SetActive(false);UnityEditor.EditorUtility.SetDirty(presentation);UnityEditor.EditorUtility.SetDirty(animator);
if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(animator))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(presentation))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(presentation);
UnityEditor.AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
var receipt=new{scene=scene.path,controller=controllerPath,layer=layer,clip=swing.name,swingSeconds=swing.length,recoverySeconds=recovery.length,avatar=animator.avatar.name,hand=hand.name,batSource=source.name,heldPrefab=heldPrefab,meshes=meshCount,batLength=desiredLength,gripAxis=new[]{gripAxis.x,gripAxis.y,gripAxis.z},gripPosition=new[]{gripPosition.x,gripPosition.y,gripPosition.z},rootMotion=animator.applyRootMotion,sceneSaved=false};
System.IO.File.WriteAllText("Documentation/Verification/AllLevelsPresentation_20261031/BatAnimation/InstallReceipt.json",Newtonsoft.Json.JsonConvert.SerializeObject(receipt,Newtonsoft.Json.Formatting.Indented));return receipt;

}}