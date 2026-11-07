using UnityEngine; using UnityEditor; using System.Linq; public static class Check { public static object Run() {
if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Edit Mode required");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Level03")throw new System.Exception("Level03 required");
var s=UnityEngine.Object.FindFirstObjectByType<MirrorOfLife.GameSession>();
var swing=s.side.GetComponent<MirrorOfLife.AdultBatSwingVisual>();
if(swing==null||swing.heldBatVisual==null)throw new System.Exception("Installed held bat required");
var held=swing.heldBatVisual;UnityEditor.Undo.RecordObject(held.transform,"Position bat grip in palm");
held.transform.localPosition=new Vector3(.10f,-.002f,0f);held.SetActive(false);
UnityEditor.PrefabUtility.SaveAsPrefabAsset(held,"Assets/_MirrorOfLife/Prefabs/Player/Equipment/PF_AdultHeldBatVisual.prefab");
UnityEditor.AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
return new{scene=scene.path,held=held.name,palmOffset=new[]{held.transform.localPosition.x,held.transform.localPosition.y,held.transform.localPosition.z},meshes=held.GetComponentsInChildren<MeshRenderer>(true).Length,sceneSaved=false};

}}
