using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    public static class LevelFourIntegration
    {
        [MenuItem("Mirror of Life/Connect Adult Exit To Elder Level 04")]
        public static void ConnectAdultExit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play and wait for compilation before wiring the stage exit.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
            const string destination = "Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity";
            const string source = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(destination) == null ||
                !EditorBuildSettings.scenes.Any(s => s.enabled && s.path == destination))
                throw new InvalidOperationException("Build the elder scene and enable it in build settings first.");
            string previous = SceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(source, OpenSceneMode.Single);
            var goals = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AdultLevelGoal>(true)).ToArray();
            if (goals.Length != 1) throw new InvalidOperationException("Expected one explicit adult exit.");
            var goal = goals[0];
            goal.advanceToElder = true;
            goal.nextSceneName = "Level04";
            goal.requiredInventoryIds = new[] { "baseball_bat", "lighter", "mouse" };
            EditorUtility.SetDirty(goal);
            foreach (var label in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TextMesh>(true)))
                if (label.name == "BossLabel") { label.text = "BOSS / BORROW A LIGHT\nE / HELP THE BOSS"; EditorUtility.SetDirty(label); }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the adult exit.");
            if (!string.IsNullOrWhiteSpace(previous) && previous != source) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            Debug.Log("Level03 exit now transfers progress to Level04; lighter, bat and mouse must remain owned.");
        }
    }
}
