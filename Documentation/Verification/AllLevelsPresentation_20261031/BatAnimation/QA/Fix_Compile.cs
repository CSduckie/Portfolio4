using UnityEngine; using UnityEditor; using System.Linq; public static class Check {public static object Run(){if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Edit Mode required");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Level03")throw new System.Exception("Level03 required");
var session=UnityEngine.Object.FindFirstObjectByType<MirrorOfLife.GameSession>();
var character=session.side.GetComponent<MirrorOfLife.SideCharacterVisual>();var animator=character.animator;
var presentation=session.side.GetComponent<MirrorOfLife.AdultBatSwingVisual>();if(presentation==null)throw new System.Exception("Install swing controller first");
var source=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_MirrorOfLife/Prefabs/Levels/Level02/StudentVisuals/PF_StudentVisual_baseball_bat.prefab");
if(source==null)throw new System.Exception("Current room bat visual missing");
var filters=source.GetComponentsInChildren<MeshFilter>(true);var sourceBounds=new Bounds();bool first=true;
foreach(var f in filters){if(f.sharedMesh==null)continue;var b=f.sharedMesh.bounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){var point=source.transform.InverseTransformPoint(f.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));if(first){sourceBounds=new Bounds(point,Vector3.zero);first=false;}else sourceBounds.Encapsulate(point);}}
if(first)throw new System.Exception("Source bat has no mesh");
var size=sourceBounds.size;int longAxis=size.x>size.y?0:1;if(size.z>size[longAxis])longAxis=2;
Vector3 sourceAxis=Vector3.zero;sourceAxis[longAxis]=1;
var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);if(hand==null)throw new System.Exception("Humanoid right hand missing");
var index=animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);var little=animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
Vector3 gripAxis=Vector3.forward,gripPosition=new Vector3(.035f,0,-.015f);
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
UnityEditor.Undo.RecordObject(presentation,"Use authored wooden bat visual");presentation.heldBatVisual=held;held.SetActive(false);UnityEditor.EditorUtility.SetDirty(presentation);
if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(presentation))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(presentation);
UnityEditor.AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
var receipt=new{scene=scene.path,sourcePrefab=UnityEditor.AssetDatabase.GetAssetPath(source),meshes=meshCount,heldPrefab=heldPrefab,heldLength=desiredLength,gripAxis=new[]{gripAxis.x,gripAxis.y,gripAxis.z},gripPosition=new[]{gripPosition.x,gripPosition.y,gripPosition.z},materials=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Distinct(System.Linq.Enumerable.SelectMany(held.GetComponentsInChildren<Renderer>(true),r=>System.Linq.Enumerable.Select(r.sharedMaterials,m=>m==null?"MISSING":m.name)))),sceneSaved=false};
System.IO.File.WriteAllText("Documentation/Verification/AllLevelsPresentation_20261031/BatAnimation/WoodenBatReceipt.json",Newtonsoft.Json.JsonConvert.SerializeObject(receipt,Newtonsoft.Json.Formatting.Indented));return receipt;
}}